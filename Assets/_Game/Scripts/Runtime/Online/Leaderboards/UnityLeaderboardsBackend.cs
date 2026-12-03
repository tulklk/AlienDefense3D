using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.Core;
using Unity.Services.Leaderboards;
using Unity.Services.Leaderboards.Exceptions;
using UgsEntry = Unity.Services.Leaderboards.Models.LeaderboardEntry;

namespace AlienDefense.Online.Leaderboards
{
    /// <summary>Unity Leaderboards SDK 2.4 adapter (read-only). Unity Services are initialized and the player signed
    /// in by the existing PlayerAuthenticationService; this class only reads. Every SDK failure is translated into a
    /// <see cref="LeaderboardBackendException"/>.</summary>
    public sealed class UnityLeaderboardsBackend : ILeaderboardsBackend
    {
        public async Task<RemoteScoresPage> GetScoresAsync(string boardId, int offset, int limit)
        {
            try
            {
                var options = new GetScoresOptions { Offset = offset, Limit = limit };
                Unity.Services.Leaderboards.Models.LeaderboardScoresPage p = await LeaderboardsService.Instance.GetScoresAsync(boardId, options);
                var page = new RemoteScoresPage { Offset = p != null ? p.Offset : offset, Total = p != null ? p.Total : 0 };
                if (p != null && p.Results != null)
                {
                    for (int i = 0; i < p.Results.Count; i++)
                    {
                        if (p.Results[i] != null) page.Entries.Add(Convert(p.Results[i]));
                    }
                }

                return page;
            }
            catch (Exception ex) when (!(ex is LeaderboardBackendException))
            {
                throw Map(ex);
            }
        }

        public async Task<RemoteScoreEntry?> GetPlayerScoreAsync(string boardId)
        {
            try
            {
                UgsEntry e = await LeaderboardsService.Instance.GetPlayerScoreAsync(boardId, new GetPlayerScoreOptions { IncludeMetadata = true });
                return e != null ? Convert(e) : (RemoteScoreEntry?)null;
            }
            catch (LeaderboardsException ex) when (ex.Reason == LeaderboardsExceptionReason.EntryNotFound)
            {
                return null; // not ranked yet
            }
            catch (Exception ex) when (!(ex is LeaderboardBackendException))
            {
                throw Map(ex);
            }
        }

        public async Task<IReadOnlyList<RemoteScoreEntry>> GetScoresForPlayersAsync(string boardId, IReadOnlyList<string> playerIds)
        {
            var list = new List<RemoteScoreEntry>();
            if (playerIds == null || playerIds.Count == 0) return list;
            try
            {
                var ids = new List<string>(playerIds);
                Unity.Services.Leaderboards.Models.LeaderboardScoresWithNotFoundPlayerIds r =
                    await LeaderboardsService.Instance.GetScoresByPlayerIdsAsync(boardId, ids, new GetScoresByPlayerIdsOptions());
                if (r != null && r.Results != null)
                {
                    for (int i = 0; i < r.Results.Count; i++)
                    {
                        if (r.Results[i] != null) list.Add(Convert(r.Results[i]));
                    }
                }

                return list;
            }
            catch (LeaderboardsException ex) when (ex.Reason == LeaderboardsExceptionReason.EntryNotFound)
            {
                return list;
            }
            catch (Exception ex) when (!(ex is LeaderboardBackendException))
            {
                throw Map(ex);
            }
        }

        public async Task<IReadOnlyList<RemoteScoreEntry>> GetPlayerRangeAsync(string boardId, int rangeLimit)
        {
            var list = new List<RemoteScoreEntry>();
            try
            {
                var options = new GetPlayerRangeOptions { RangeLimit = rangeLimit };
                Unity.Services.Leaderboards.Models.LeaderboardScores r = await LeaderboardsService.Instance.GetPlayerRangeAsync(boardId, options);
                if (r != null && r.Results != null)
                {
                    for (int i = 0; i < r.Results.Count; i++)
                    {
                        if (r.Results[i] != null) list.Add(Convert(r.Results[i]));
                    }
                }

                return list;
            }
            catch (LeaderboardsException ex) when (ex.Reason == LeaderboardsExceptionReason.EntryNotFound)
            {
                return list;
            }
            catch (Exception ex) when (!(ex is LeaderboardBackendException))
            {
                throw Map(ex);
            }
        }

        private static RemoteScoreEntry Convert(UgsEntry e)
        {
            // PlayerName is untrusted (a player can set it through the API): the adapter shows it only through
            // CommanderNamePolicy.SafeDisplayName, which falls back to the neutral "Commander-XXXX" alias.
            return new RemoteScoreEntry(e.PlayerId, e.Rank, e.Score, e.UpdatedTime, e.Metadata, e.PlayerName);
        }

        public static LeaderboardBackendError MapReason(LeaderboardsExceptionReason reason)
        {
            switch (reason)
            {
                case LeaderboardsExceptionReason.NoInternetConnection: return LeaderboardBackendError.Network;
                case LeaderboardsExceptionReason.Unauthorized:
                case LeaderboardsExceptionReason.AccessTokenMissing:
                case LeaderboardsExceptionReason.PlayerIdMissing: return LeaderboardBackendError.Unauthorized;
                case LeaderboardsExceptionReason.LeaderboardNotFound: return LeaderboardBackendError.BoardNotFound;
                case LeaderboardsExceptionReason.EntryNotFound: return LeaderboardBackendError.EntryNotFound;
                case LeaderboardsExceptionReason.TooManyRequests: return LeaderboardBackendError.RateLimited;
                case LeaderboardsExceptionReason.ServiceUnavailable: return LeaderboardBackendError.ServiceUnavailable;
                case LeaderboardsExceptionReason.InvalidArgument:
                case LeaderboardsExceptionReason.ProjectIdMissing:
                case LeaderboardsExceptionReason.LeaderboardBucketed:
                case LeaderboardsExceptionReason.LeaderboardNotBucketed:
                case LeaderboardsExceptionReason.LeaderboardNotTiered: return LeaderboardBackendError.InvalidRequest;
                default: return LeaderboardBackendError.Unknown;
            }
        }

        public static LeaderboardBackendException Map(Exception ex)
        {
            switch (ex)
            {
                case LeaderboardsRateLimitedException rl:
                    return new LeaderboardBackendException(LeaderboardBackendError.RateLimited, rl.RetryAfter);
                case LeaderboardsException le:
                {
                    LeaderboardBackendError kind = MapReason(le.Reason);
                    if (kind == LeaderboardBackendError.Unknown) kind = MapCommon(le.ErrorCode);
                    return new LeaderboardBackendException(kind);
                }
                case RequestFailedException rf:
                    return new LeaderboardBackendException(MapCommon(rf.ErrorCode));
                case TimeoutException _:
                    return new LeaderboardBackendException(LeaderboardBackendError.Timeout);
                default:
                    return new LeaderboardBackendException(LeaderboardBackendError.Unknown, 0f, ex.GetType().Name);
            }
        }

        private static LeaderboardBackendError MapCommon(int code)
        {
            switch (code)
            {
                case CommonErrorCodes.TransportError: return LeaderboardBackendError.Network;
                case CommonErrorCodes.Timeout: return LeaderboardBackendError.Timeout;
                case CommonErrorCodes.ServiceUnavailable: return LeaderboardBackendError.ServiceUnavailable;
                case CommonErrorCodes.TooManyRequests: return LeaderboardBackendError.RateLimited;
                case CommonErrorCodes.InvalidToken:
                case CommonErrorCodes.TokenExpired:
                case CommonErrorCodes.Forbidden:
                case CommonErrorCodes.ProjectPolicyAccessDenied:
                case CommonErrorCodes.PlayerPolicyAccessDenied: return LeaderboardBackendError.Unauthorized;
                case CommonErrorCodes.NotFound: return LeaderboardBackendError.BoardNotFound;
                default: return LeaderboardBackendError.Unknown;
            }
        }
    }
}
