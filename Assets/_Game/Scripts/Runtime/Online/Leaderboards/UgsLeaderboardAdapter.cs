using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AlienDefense.Leaderboards;
using AlienDefense.Online.Authentication;

namespace AlienDefense.Online.Leaderboards
{
    /// <summary>Online Galactic board backed by Unity Leaderboards (READ) plus an optional trusted submitter (WRITE).
    ///
    /// Owned by ApplicationCompositionRoot (one instance for the app's lifetime; ApplicationServices are rebuilt per
    /// scene) and handed to LeaderboardService as its ILeaderboardRemoteAdapter. Rules:
    /// - Uses the existing IPlayerAuthenticationService: never initializes Unity Services, never signs in or out.
    ///   Nothing is requested until <see cref="IPlayerAuthenticationService.IsAuthorized"/>.
    /// - Session cache per board, scoped to one player id: a PlayerIdChanged clears it and bumps a generation, so
    ///   answers to requests started for the previous id are delivered as Cancelled, never shown.
    /// - Identical concurrent requests share one network call; a page fetched less than MinRefreshSeconds ago is
    ///   served from cache (rapid Refresh never spams the backend).
    /// - Failures back off exponentially (2, 4, 8 ... 60 s, or the server's Retry-After); no automatic retry loop -
    ///   only the player's Refresh / reopen or a successful sign-in triggers a new request.
    /// - Callbacks run on the caller's synchronization context (Unity main thread); exceptions never escape.</summary>
    public sealed class UgsLeaderboardAdapter : ILeaderboardRemoteAdapter, ILeaderboardCacheSource, IDisposable
    {
        public const float DefaultMinRefreshSeconds = 5f;
        public const float BaseBackoffSeconds = 2f;
        public const float MaxBackoffSeconds = 60f;
        public const int AroundRange = 2;

        private readonly IPlayerAuthenticationService _auth;
        private readonly ILeaderboardsBackend _backend;
        private readonly ITrustedScoreSubmitter _submitter;
        private readonly string _boardId;
        private readonly int _topLimit;
        private readonly float _minRefreshSeconds;
        private readonly Func<DateTime> _utcNow;
        private readonly Action<string> _log;
        private readonly string _submissionEnvironment;
        /// <summary>Prefix of the per-season boards ("galactic_season_" -> galactic_season_s001, ...).</summary>
        private readonly string _seasonBoardPrefix;
        private readonly bool _seasonEnabled;

        /// <summary>The CURRENT season board as the server named it (validated against the prefix); null until known.</summary>
        private string _currentSeasonBoardId;
        private readonly Dictionary<string, LeaderboardPage> _cache = new Dictionary<string, LeaderboardPage>();
        private readonly Dictionary<string, List<Action<LeaderboardPage>>> _inFlight = new Dictionary<string, List<Action<LeaderboardPage>>>();

        private string _cacheOwner;
        private int _generation;
        private int _failureStrikes;
        private DateTime _blockedUntilUtc = DateTime.MinValue;
        private LeaderboardPageStatus _lastFailure;

        /// <summary>-1 unknown (assume 0-based, the Unity Leaderboards convention), 0 = 0-based, 1 = 1-based.</summary>
        private int _rankBase = -1;
        private bool _disposed;

        public UgsLeaderboardAdapter(IPlayerAuthenticationService auth, ILeaderboardsBackend backend, ITrustedScoreSubmitter submitter,
            string boardId, int topLimit = 100, float minRefreshSeconds = DefaultMinRefreshSeconds, Func<DateTime> utcNow = null,
            Action<string> log = null, string submissionEnvironment = null, string seasonBoardId = null, bool seasonEnabled = false)
        {
            _auth = auth ?? throw new ArgumentNullException(nameof(auth));
            _backend = backend ?? throw new ArgumentNullException(nameof(backend));
            _submitter = submitter ?? new UnavailableTrustedScoreSubmitter();
            _boardId = boardId;
            _topLimit = Math.Max(1, topLimit);
            _minRefreshSeconds = Math.Max(0f, minRefreshSeconds);
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
            _log = log;
            _submissionEnvironment = submissionEnvironment;
            _seasonBoardPrefix = seasonBoardId;
            _seasonEnabled = seasonEnabled && !string.IsNullOrEmpty(seasonBoardId);
            _cacheOwner = _auth.PlayerId;
            _auth.PlayerIdChanged += HandlePlayerIdChanged;
        }

        public bool IsConfigured => !string.IsNullOrEmpty(_boardId);
        public bool CanSubmitScores => _submitter.IsAvailable;
        public string BoardId => _boardId;
        public int TopLimit => _topLimit;

        /// <summary>Diagnostics: backend calls made (tests, play-test logs).</summary>
        public int NetworkCalls { get; private set; }

        public float SecondsUntilNextAttempt
        {
            get
            {
                double s = (_blockedUntilUtc - _utcNow()).TotalSeconds;
                return s > 0 ? (float)s : 0f;
            }
        }

        // ------------------------------------------------------------------ reads

        public void FetchPage(LeaderboardQuery query, Action<LeaderboardPage> onDone)
        {
            if (onDone == null)
            {
                return;
            }

            bool seasonal = query.Category == LeaderboardCategory.Seasonal && _seasonEnabled;
            if (_disposed || !IsConfigured || (query.Category != LeaderboardCategory.Global && !seasonal))
            {
                onDone(Simple(query, LeaderboardPageStatus.Unsupported, "This online board is not available yet."));
                return;
            }

            SyncOwner();
            string key = query.CacheKey;
            _cache.TryGetValue(key, out LeaderboardPage cached);

            if (!_auth.IsAuthorized)
            {
                onDone(cached != null
                    ? AsCached(cached, LeaderboardPageStatus.NotSignedIn)
                    : Simple(query, LeaderboardPageStatus.NotSignedIn, "Not signed in to Unity Gaming Services."));
                return;
            }

            DateTime now = _utcNow();
            if (cached != null && (now - cached.FetchedUtc).TotalSeconds < _minRefreshSeconds)
            {
                onDone(cached);
                return;
            }

            if (now < _blockedUntilUtc)
            {
                onDone(cached != null ? AsCached(cached, _lastFailure) : Simple(query, _lastFailure, "Retrying too soon."));
                return;
            }

            if (_inFlight.TryGetValue(key, out List<Action<LeaderboardPage>> waiting))
            {
                waiting.Add(onDone);
                return;
            }

            var waiters = new List<Action<LeaderboardPage>>(2) { onDone };
            _inFlight[key] = waiters;
            _ = RunFetchAsync(query, key, waiters, _generation, _auth.PlayerId);
        }

        public bool TryGetCachedPage(LeaderboardQuery query, out LeaderboardPage page)
        {
            SyncOwner();
            return _cache.TryGetValue(query.CacheKey, out page);
        }

        private async Task RunFetchAsync(LeaderboardQuery query, string key, List<Action<LeaderboardPage>> waiters, int generation, string owner)
        {
            LeaderboardPage page;
            try
            {
                page = await BuildPageAsync(query, owner);
                _failureStrikes = 0;
                _blockedUntilUtc = DateTime.MinValue;
            }
            catch (LeaderboardBackendException ex)
            {
                page = FailurePage(query, key, ex);
            }
            catch (Exception ex)
            {
                _log?.Invoke("[Leaderboard] Unexpected error: " + ex.GetType().Name);
                page = FailurePage(query, key, new LeaderboardBackendException(LeaderboardBackendError.Unknown));
            }

            if (_inFlight.TryGetValue(key, out List<Action<LeaderboardPage>> current) && ReferenceEquals(current, waiters))
            {
                _inFlight.Remove(key);
            }

            if (_disposed || generation != _generation || owner != _auth.PlayerId)
            {
                page = Simple(query, LeaderboardPageStatus.Cancelled, "Answer for a previous player id ignored.");
            }
            else if ((page.Status == LeaderboardPageStatus.Ok || page.Status == LeaderboardPageStatus.Empty) && !page.IsCached)
            {
                _cache[key] = page;
            }

            for (int i = 0; i < waiters.Count; i++)
            {
                try
                {
                    waiters[i](page);
                }
                catch (Exception ex)
                {
                    UnityEngine.Debug.LogException(ex);
                }
            }
        }

        private async Task<LeaderboardPage> BuildPageAsync(LeaderboardQuery query, string owner)
        {
            var page = new LeaderboardPage
            {
                Source = LeaderboardDataSource.Online,
                Query = query,
                DisplayLimit = _topLimit,
            };

            int limit = Math.Min(query.Count, _topLimit - query.Offset);
            if (limit <= 0)
            {
                page.Status = LeaderboardPageStatus.Ok;
                page.TotalCount = _topLimit;
                page.FetchedUtc = _utcNow();
                return page;
            }

            string boardId = _boardId;
            if (query.Category == LeaderboardCategory.Seasonal)
            {
                boardId = _currentSeasonBoardId ?? await ResolveSeasonBoardAsync();
                if (boardId == null)
                {
                    // No active season from the server (upcoming / disabled / unreachable): no board is guessed.
                    page.Status = LeaderboardPageStatus.Unsupported;
                    page.Message = "No Galactic Season is active right now.";
                    page.FetchedUtc = _utcNow();
                    return page;
                }
            }

            NetworkCalls++;
            RemoteScoresPage top = await _backend.GetScoresAsync(boardId, query.Offset, limit);
            DetectRankBase(top, query.Offset);
            page.TotalCount = Math.Max(0, top.Total);
            for (int i = 0; i < top.Entries.Count; i++)
            {
                page.Entries.Add(ToEntry(top.Entries[i], owner));
            }

            if (query.Offset == 0)
            {
                NetworkCalls++;
                RemoteScoreEntry? me = await _backend.GetPlayerScoreAsync(boardId);
                if (me.HasValue)
                {
                    page.PlayerEntry = ToEntry(me.Value, owner);
                    page.PlayerEntry.IsCurrentPlayer = true;
                    if (ServerBoardMetadata.TryParse(me.Value.Metadata, out Dictionary<string, int> bests, out int formula))
                    {
                        page.PlayerEntry.ServerLevelBests = bests;
                        page.PlayerEntry.ServerFormulaVersion = formula;
                    }
                    if (page.PlayerEntry.Rank > _topLimit)
                    {
                        NetworkCalls++;
                        IReadOnlyList<RemoteScoreEntry> around = await _backend.GetPlayerRangeAsync(boardId, AroundRange);
                        for (int i = 0; i < around.Count; i++)
                        {
                            LeaderboardEntry e = ToEntry(around[i], owner);
                            if (e.Rank > _topLimit) page.AroundPlayer.Add(e);
                        }
                    }
                }
            }

            page.Status = page.Entries.Count == 0 && query.Offset == 0 ? LeaderboardPageStatus.Empty : LeaderboardPageStatus.Ok;
            page.FetchedUtc = _utcNow();
            return page;
        }

        private void DetectRankBase(RemoteScoresPage top, int requestedOffset)
        {
            if (top.Entries.Count == 0) return;
            int first = top.Entries[0].RawRank;
            if (first == requestedOffset) _rankBase = 0;
            else if (first == requestedOffset + 1) _rankBase = 1;
        }

        private LeaderboardEntry ToEntry(RemoteScoreEntry r, string owner)
        {
            double score = double.IsNaN(r.Score) || double.IsInfinity(r.Score) ? 0d : Math.Max(0d, Math.Min(int.MaxValue, r.Score));
            int rank = r.RawRank + (_rankBase == 1 ? 0 : 1);
            return new LeaderboardEntry
            {
                Rank = Math.Max(1, rank),
                Kind = LeaderboardEntryKind.Player,
                PublicId = CommanderAlias.Tag(r.PlayerId), // short tag only - the full id never reaches the UI
                // Same name as the Unity Dashboard / Account Center, filtered (reserved / blocked words -> alias).
                DisplayName = AlienDefense.Online.Identity.CommanderNamePolicy.SafeDisplayName(r.PlayerName, r.PlayerId),
                Handle = AlienDefense.Online.Identity.CommanderNamePolicy.PublicHandle(r.PlayerName),
                AvatarId = 0,
                Score = (int)Math.Round(score),
                AchievedUtcTicks = r.UpdatedUtc.Ticks,
                IsCurrentPlayer = !string.IsNullOrEmpty(owner) && r.PlayerId == owner,
            };
        }

        private LeaderboardPage FailurePage(LeaderboardQuery query, string key, LeaderboardBackendException ex)
        {
            LeaderboardPageStatus status;
            string message;
            bool backoff = true;
            switch (ex.Error)
            {
                case LeaderboardBackendError.Network:
                    status = LeaderboardPageStatus.NetworkError;
                    message = "No connection to the galactic network.";
                    break;
                case LeaderboardBackendError.Timeout:
                    status = LeaderboardPageStatus.Timeout;
                    message = "The leaderboard server did not answer in time.";
                    break;
                case LeaderboardBackendError.Unauthorized:
                    status = LeaderboardPageStatus.Unauthorized;
                    message = "The leaderboard refused this session.";
                    break;
                case LeaderboardBackendError.BoardNotFound:
                    status = LeaderboardPageStatus.BoardNotFound;
                    message = "Leaderboard '" + _boardId + "' was not found in this Unity environment.";
                    break;
                case LeaderboardBackendError.RateLimited:
                    status = LeaderboardPageStatus.RateLimited;
                    message = "Too many requests - please wait a moment.";
                    break;
                case LeaderboardBackendError.EntryNotFound:
                    status = LeaderboardPageStatus.Empty;
                    message = null;
                    backoff = false;
                    break;
                default:
                    status = LeaderboardPageStatus.ServiceError;
                    message = "The leaderboard service had a problem.";
                    break;
            }

            if (backoff)
            {
                _failureStrikes++;
                double wait = Math.Min(MaxBackoffSeconds, BaseBackoffSeconds * Math.Pow(2, _failureStrikes - 1));
                wait = Math.Max(wait, ex.RetryAfterSeconds);
                _blockedUntilUtc = _utcNow().AddSeconds(wait);
                _lastFailure = status;
                _log?.Invoke("[Leaderboard] " + status + " (next attempt in " + wait.ToString("0") + " s)");
            }

            if (_cache.TryGetValue(key, out LeaderboardPage cached) && status != LeaderboardPageStatus.BoardNotFound)
            {
                LeaderboardPage copy = AsCached(cached, status);
                copy.Message = message;
                return copy;
            }

            LeaderboardPage page = Simple(query, status, message);
            page.DisplayLimit = _topLimit;
            return page;
        }

        private static LeaderboardPage AsCached(LeaderboardPage source, LeaderboardPageStatus reason)
        {
            var copy = new LeaderboardPage
            {
                Status = source.Status,
                Source = source.Source,
                Query = source.Query,
                TotalCount = source.TotalCount,
                PlayerEntry = source.PlayerEntry,
                Message = source.Message,
                FetchedUtc = source.FetchedUtc,
                DisplayLimit = source.DisplayLimit,
                IsCached = true,
                CachedReason = reason,
            };
            copy.Entries.AddRange(source.Entries);
            copy.AroundPlayer.AddRange(source.AroundPlayer);
            return copy;
        }

        private LeaderboardPage Simple(LeaderboardQuery query, LeaderboardPageStatus status, string message)
        {
            return new LeaderboardPage
            {
                Status = status,
                Source = LeaderboardDataSource.Online,
                Query = query,
                Message = message,
                FetchedUtc = _utcNow(),
            };
        }

        // ------------------------------------------------------------------ identity

        private void SyncOwner()
        {
            if (_auth.PlayerId != _cacheOwner) HandlePlayerIdChanged(_auth.PlayerId);
        }

        private void HandlePlayerIdChanged(string playerId)
        {
            if (playerId == _cacheOwner && _cache.Count == 0) return;
            _cacheOwner = playerId;
            _generation++;
            _cache.Clear();
            _inFlight.Clear(); // their callers get Cancelled when the old requests complete
            _failureStrikes = 0;
            _blockedUntilUtc = DateTime.MinValue;
            _log?.Invoke("[Leaderboard] Player id changed - online cache cleared.");
        }

        // ------------------------------------------------------------------ writes (trusted path only)

        public SubmissionOutcome? LastSubmissionOutcome { get; private set; }

        /// <summary>UTC time of <see cref="LastSubmissionOutcome"/>.</summary>
        public DateTime LastSubmissionUtc { get; private set; }

        /// <summary>Last run-ticket answer of this session (diagnostics / E2E); null before the first level start.</summary>
        public RunTicketResult? LastRunTicket { get; private set; }

        public void BeginRun(string runId, string levelId)
        {
            bool environmentOk = !string.IsNullOrEmpty(_auth.EnvironmentName)
                                 && (string.IsNullOrEmpty(_submissionEnvironment) || _auth.EnvironmentName == _submissionEnvironment);
            if (!CanSubmitScores || !_auth.IsAuthorized || _disposed || !environmentOk
                || string.IsNullOrEmpty(runId) || string.IsNullOrEmpty(levelId))
            {
                // Started offline / signed out: the run is not ticketed (in "enforce" mode it then stays a personal
                // record only - the server refuses an improvement it never saw start).
                LastRunTicket = new RunTicketResult(RunTicketStatus.Unavailable, "not_ready");
                return;
            }

            _ = RunBeginAsync(runId, levelId);
        }

        private async Task RunBeginAsync(string runId, string levelId)
        {
            RunTicketResult result;
            try
            {
                result = await _submitter.StartRunAsync(runId, levelId);
            }
            catch (Exception ex)
            {
                result = new RunTicketResult(RunTicketStatus.Failed, ex.GetType().Name);
            }

            LastRunTicket = result;
            _log?.Invoke("[Leaderboard] Run ticket " + levelId + ": " + result.Status + (result.Reason != null ? " (" + result.Reason + ")" : string.Empty));
        }

        public void Submit(ScoreSubmission submission, Action<SubmissionOutcome> onDone)
        {
            // Never write when the UGS environment actually initialized is unknown or differs from the one this
            // submission path was enabled for (a development build must never write production, and vice versa).
            bool environmentOk = !string.IsNullOrEmpty(_auth.EnvironmentName)
                                 && (string.IsNullOrEmpty(_submissionEnvironment) || _auth.EnvironmentName == _submissionEnvironment);
            if (!CanSubmitScores || !_auth.IsAuthorized || _disposed || !environmentOk)
            {
                onDone?.Invoke(new SubmissionOutcome(SubmissionStatus.RetryLater, environmentOk ? "not_ready" : "environment_mismatch"));
                return;
            }

            _ = RunSubmitAsync(submission, onDone, _generation);
        }

        private async Task RunSubmitAsync(ScoreSubmission submission, Action<SubmissionOutcome> onDone, int generation)
        {
            SubmissionOutcome outcome;
            try
            {
                outcome = await _submitter.SubmitAsync(submission);
            }
            catch (Exception ex)
            {
                _log?.Invoke("[Leaderboard] Submission failed: " + ex.GetType().Name);
                outcome = new SubmissionOutcome(SubmissionStatus.RetryLater, "client_exception");
            }

            if (generation != _generation)
            {
                // Identity changed mid-flight: the server credited the account that SENT it (its own context), which is
                // the queue owner - keep the local copy so that account re-confirms it (idempotent) when it is back.
                outcome = new SubmissionOutcome(SubmissionStatus.RetryLater, "identity_changed");
            }
            else if (outcome.Status == SubmissionStatus.Accepted || outcome.Status == SubmissionStatus.Duplicate)
            {
                _cache.Clear(); // ranks changed: the next read verifies the new entry on the server
            }

            LastSubmissionOutcome = outcome;
            LastSubmissionUtc = _utcNow();
            try
            {
                onDone?.Invoke(outcome);
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogException(ex);
            }
        }

        // ------------------------------------------------------------------ not on the backend yet

        public void FetchSeasonResult(Action<VerifiedSeasonResult?> onDone) => onDone?.Invoke(null);

        /// <summary>The current season from get_galactic_season (server clock). Null when seasons are not enabled for
        /// this build's environment, offline, or the server says disabled - the UI then shows "coming soon", never a
        /// countdown the server did not give. The end time is re-based on the server clock (device clock skew).</summary>
        public void FetchCurrentSeason(Action<SeasonInfo?> onDone)
        {
            if (onDone == null) return;
            if (!_seasonEnabled || _disposed || !_auth.IsAuthorized)
            {
                onDone(null);
                return;
            }

            _ = RunSeasonAsync(onDone, _generation);
        }

        private async Task RunSeasonAsync(Action<SeasonInfo?> onDone, int generation)
        {
            SeasonInfo? info = null;
            try
            {
                GalacticSeasonAnswer a = await _submitter.GetSeasonAsync();
                info = ToSeasonInfo(a);
            }
            catch (Exception ex)
            {
                _log?.Invoke("[Leaderboard] Season read failed: " + ex.GetType().Name);
            }

            if (_disposed || generation != _generation) info = null;
            onDone(info);
        }

        /// <summary>Season answer -> SeasonInfo re-based on the SERVER clock; remembers the current season board. Null
        /// for anything but an active, well-formed season.</summary>
        private SeasonInfo? ToSeasonInfo(GalacticSeasonAnswer a)
        {
            if (a == null || a.status != "ok" || string.IsNullOrEmpty(a.seasonId) || a.endUtcMs <= a.startUtcMs) return null;
            if (a.state != "active" || !IsSeasonBoardId(a.boardId, _seasonBoardPrefix))
            {
                _currentSeasonBoardId = null;
                return null;
            }

            _currentSeasonBoardId = a.boardId;
            DateTime deviceNow = _utcNow();
            DateTime start = deviceNow.AddMilliseconds(a.startUtcMs - a.serverNowMs);
            DateTime end = deviceNow.AddMilliseconds(a.endUtcMs - a.serverNowMs);
            DateTime graceEnd = a.graceEndUtcMs > a.endUtcMs ? deviceNow.AddMilliseconds(a.graceEndUtcMs - a.serverNowMs) : end;
            var history = new List<SeasonHistoryRecord>();
            if (a.history != null)
            {
                foreach (SeasonHistoryEntry h in a.history)
                {
                    if (h == null || string.IsNullOrEmpty(h.seasonId) || h.score <= 0) continue;
                    history.Add(new SeasonHistoryRecord(h.seasonId, Math.Max(0, h.seasonNumber), h.score, Math.Max(0, h.rank), h.finalized));
                }
            }

            return new SeasonInfo(a.seasonId, start, end, 0, a.score, a.previousSeasonId, a.previousScore, a.rewardsEnabled,
                Math.Max(0, a.seasonNumber), graceEnd, Math.Max(0, a.previousRank), history);
        }

        private async Task<string> ResolveSeasonBoardAsync()
        {
            if (!_seasonEnabled) return null;
            try
            {
                ToSeasonInfo(await _submitter.GetSeasonAsync());
            }
            catch (Exception ex)
            {
                _log?.Invoke("[Leaderboard] Season read failed: " + ex.GetType().Name);
            }

            return _currentSeasonBoardId;
        }

        /// <summary>Only "&lt;prefix&gt;s" + 3 digits is accepted as a season board: a tampered or unexpected id never
        /// redirects reads to another board (All-Time included).</summary>
        public static bool IsSeasonBoardId(string boardId, string prefix)
        {
            if (string.IsNullOrEmpty(boardId) || string.IsNullOrEmpty(prefix)) return false;
            if (boardId.Length != prefix.Length + 4 || !boardId.StartsWith(prefix, StringComparison.Ordinal) || boardId[prefix.Length] != 's') return false;
            for (int i = prefix.Length + 1; i < boardId.Length; i++)
            {
                if (boardId[i] < '0' || boardId[i] > '9') return false;
            }

            return true;
        }

        public bool HasSeasonBoard => _seasonEnabled;

        /// <summary>Unity Leaderboards has no per-player visibility flag: hiding needs a trusted endpoint (not deployed),
        /// so the choice stays "saved on this device, not synced".</summary>
        public void SetVisibility(bool isPublic, Action<bool> onDone) => onDone?.Invoke(false);

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _auth.PlayerIdChanged -= HandlePlayerIdChanged;
            _cache.Clear();
            _inFlight.Clear();
        }
    }
}
