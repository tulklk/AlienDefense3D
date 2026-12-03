using System;
using System.Collections.Generic;
using AlienDefense.Core;
using AlienDefense.Meta;
using AlienDefense.Missions;
using AlienDefense.Save;
using UnityEngine;

namespace AlienDefense.Leaderboards
{
    public enum SeasonRewardClaimResult
    {
        Success = 0,
        NotVerified = 1,
        SeasonNotClosed = 2,
        NoRewardForRank = 3,
        AlreadyClaimed = 4,
        InvalidReward = 5,
        Unavailable = 6
    }

    /// <summary>Galactic Leaderboard application service (ApplicationServices.Leaderboard).
    ///
    /// Offline (this build - no backend): records this device's own verified victories as personal records and builds
    /// the Campaign and Level Records boards from them, clearly labelled "Personal Records - Offline". Global and
    /// Seasonal boards ask the remote adapter; the default adapter answers "not connected" and nothing is faked.
    ///
    /// Online (future): the same queries go to an ILeaderboardRemoteAdapter; results are cached per board, refreshes
    /// are rate-limited, slow requests time out, and late answers to a replaced request are dropped. Submissions are
    /// queued in the save (idempotent per run id) and retried until the server acknowledges them.</summary>
    public sealed partial class LeaderboardService
    {
        private readonly PlayerProfileService _profile;
        private readonly LeaderboardConfig _config;
        private readonly LevelCatalog _levels;
        private readonly ILeaderboardRemoteAdapter _remote;
        private readonly Func<int> _achievementCount;
        private readonly Dictionary<string, LeaderboardPage> _cache = new Dictionary<string, LeaderboardPage>();
        private readonly Dictionary<string, float> _cacheTime = new Dictionary<string, float>();
        private float _clock;
        private readonly List<RunRecordSnapshot> _runs = new List<RunRecordSnapshot>(16);
        private readonly List<int> _bestScores = new List<int>(8);

        private int _requestSerial;
        private int _pendingId;
        private float _pendingElapsed;
        private LeaderboardQuery _pendingQuery;
        private Action<LeaderboardPage> _pendingCallback;
        private bool _submitting;

        public LeaderboardService(PlayerProfileService profile, LeaderboardConfig config, LevelCatalog levels,
            ILeaderboardRemoteAdapter remote = null, Func<int> achievementCount = null, PersonalBestNote bestNote = null,
            Func<string> onlinePlayerId = null, IFriendsProvider friends = null)
        {
            _onlinePlayerId = onlinePlayerId;
            _friends = friends ?? new UnavailableFriendsProvider();
            _bestNote = bestNote ?? new PersonalBestNote();
            _profile = profile;
            _config = config;
            _levels = levels;
            _remote = remote ?? new NotConfiguredLeaderboardAdapter();
            _achievementCount = achievementCount;
        }

        private readonly PersonalBestNote _bestNote;

        /// <summary>The signed-in Unity player id (null while not authorized). Owner of queued victories.</summary>
        private readonly Func<string> _onlinePlayerId;

        /// <summary>Editor tools / automated tests set this so their victories never reach an online board.</summary>
        public static bool SuppressSubmissionsForTests;

        /// <summary>Pending victories older than this are dropped (bounded queue lifetime).</summary>
        public const int MaxPendingAgeDays = 30;

        public bool IsAvailable => _profile != null && _config != null;
        public LeaderboardConfig Config => _config;

        /// <summary>Score SUBMISSION pipeline active: a configured backend with a TRUSTED submission path AND an
        /// approved score formula. Only then are victories queued for upload (victories observed while it is active;
        /// older local history is never uploaded).</summary>
        public bool IsOnline => _remote.IsConfigured && _remote.CanSubmitScores && _config != null && _config.FormulaApproved;

        /// <summary>Victories of the signed-in account still waiting for the server ("Pending Sync").</summary>
        public int PendingSubmissionCount => _profile != null ? _profile.CountPendingLeaderboardSubmissions(_onlinePlayerId?.Invoke()) : 0;

        /// <summary>An online board can be READ (real players, real ranks) - independent of submission.</summary>
        public bool IsOnlineReadAvailable => _remote.IsConfigured;

        /// <summary>The last real answer for this board, if any (this scene's cache first, then the app-lifetime adapter
        /// cache). Shown while a fresh request runs - never presented as live.</summary>
        public bool TryGetCachedOnlinePage(LeaderboardQuery query, out LeaderboardPage page)
        {
            if (_cache.TryGetValue(query.CacheKey, out page)) return true;
            if (_remote is ILeaderboardCacheSource source && source.TryGetCachedPage(query, out page)) return true;
            page = null;
            return false;
        }

        /// <summary>Drops every cached online page and any pending request (identity changed, sign-out...).</summary>
        public void InvalidateOnlineCache()
        {
            _cache.Clear();
            _cacheTime.Clear();
            CancelPending();
        }

        public bool IsRequestPending => _pendingCallback != null;

        // ------------------------------------------------------------------ recording

        private bool _backfillChecked;

        /// <summary>Once per session: levels won before personal records shipped get a record from the saved campaign
        /// progress (best HP %, completion count) - real progress, scored with the same formula, marked as an earlier
        /// victory, never submitted online.</summary>
        public void EnsureBackfill()
        {
            if (_backfillChecked || !IsAvailable || _levels == null)
            {
                return;
            }

            _backfillChecked = true;
            _profile.BeginBatch();
            try
            {
                MigratePersonalScores();
                for (int i = 0; i < _levels.Count; i++)
                {
                    LevelCatalogEntry entry = _levels.GetEntry(i);
                    if (entry == null || string.IsNullOrEmpty(entry.LevelId)) continue;
                    LevelProgressSnapshot p = _profile.GetLevelProgress(entry.LevelId);
                    if (!p.IsCompleted) continue;
                    int hp = Mathf.Clamp(p.BestRemainingHpPercent, 0, 100);
                    int score = LeaderboardScoring.RunScore(_config, entry.LevelId, hp);
                    if (score <= 0) continue; // no score rule for this level
                    _profile.TryBackfillLevelRecord(entry.LevelId, score, hp, Mathf.Max(1, p.CompletionCount), hp >= 100 ? 1 : 0);
                }
            }
            finally
            {
                _profile.EndBatch();
            }
        }

        /// <summary>Re-scores stored personal records with the active formula once (v1 -> v2). The old v1 score of a
        /// "previous best" is turned back into its HP % (v1 is invertible) and re-scored.</summary>
        private void MigratePersonalScores()
        {
            int target = _config.FormulaVersion;
            _profile.MigrateLeaderboardScores(target,
                (levelId, hp) => LeaderboardScoring.RunScore(_config, levelId, hp),
                (levelId, oldScore) =>
                {
                    LevelScoreRule rule = _config.FindRule(levelId);
                    for (int hp = 0; hp <= 100; hp++)
                    {
                        if (LeaderboardScoring.RunScore(rule, hp, _config.PointsPerHpPercent, _config.PerfectClearBonus) == oldScore)
                        {
                            return LeaderboardScoring.RunScore(_config, levelId, hp);
                        }
                    }

                    return 0; // unknown: the "previous best" note is dropped rather than shown wrong
                });
        }

        public static bool IsLegacyRun(LeaderboardEntry e) =>
            e != null && e.PublicId != null && e.PublicId.StartsWith(PlayerProfileService.LegacyRunPrefix, StringComparison.Ordinal);

        /// <summary>A campaign level started with this run id (the same id its victory is recorded with): ask the server
        /// for a run ticket so it knows the REAL start time. Fire and forget; offline / cheat / unknown level = nothing.</summary>
        public void BeginRun(string levelId, string runId)
        {
            if (!IsAvailable || !IsOnline || string.IsNullOrEmpty(runId) || _config.FindRule(levelId) == null) return;
            if (AlienDefense.Base.BaseHealthService.DebugInvulnerable || SuppressSubmissionsForTests) return;
            _remote.BeginRun(runId, levelId);
        }

        /// <summary>Records a confirmed victory as a personal record (idempotent per run id). Invalid or implausible
        /// runs are rejected and change nothing.</summary>
        public RunValidation RecordVictory(in BattleMissionReport report)
        {
            if (!IsAvailable)
            {
                return RunValidation.UnknownLevel;
            }

            EnsureBackfill();
            RunValidation validation = LeaderboardScoring.Validate(_config, report.LevelId, report.RunId, report.Victory,
                report.RemainingHpPercent, report.CombatSeconds);
            if (validation != RunValidation.Valid)
            {
                Debug.LogWarning("[LeaderboardService] Run not recorded (" + validation + "): " + report.LevelId + " " + report.RunId);
                return validation;
            }

            int score = LeaderboardScoring.RunScore(_config, report.LevelId, report.RemainingHpPercent);
            var run = new RunRecordSnapshot(report.LevelId, report.RunId, score, report.RemainingHpPercent, report.CombatSeconds,
                DateTime.UtcNow.Ticks, report.FinalBossDefeated);
            // A run played with a debug cheat (invulnerable base, test tools) is a personal record at most - it is never
            // queued for the public board (2026-11-21: Editor test runs reached production with a 100% HP cheat).
            bool cheated = AlienDefense.Base.BaseHealthService.DebugInvulnerable || SuppressSubmissionsForTests;
            if (cheated && IsOnline)
            {
                Debug.LogWarning("[LeaderboardService] Debug cheat active - this victory is NOT sent to the online board.");
            }

            bool queue = IsOnline && !cheated;
            if (!_profile.TryRecordLeaderboardRun(run, _config.MaxRunsPerLevel, queue, queue ? _onlinePlayerId?.Invoke() : null))
            {
                return RunValidation.Duplicate;
            }

            NotePersonalBest(report.LevelId);

            _cache.Clear();
            if (IsOnline)
            {
                FlushSubmissions();
            }

            return RunValidation.Valid;
        }

        public const int SubmitBaseDelaySeconds = 30;
        public const int SubmitMaxDelaySeconds = 6 * 3600;
        public const int SubmitMaxAttempts = 12;

        /// <summary>Last server answer of this app session (root-owned adapter, survives scene loads).</summary>
        public SubmissionOutcome? LastSubmissionOutcome => _remote.LastSubmissionOutcome;

        /// <summary>First blocked reason of the signed-in account's queue ("replay:level_02", "outdated"), or null.</summary>
        public string FirstBlockedReason => _profile != null ? _profile.FirstBlockedLeaderboardReason(_onlinePlayerId?.Invoke()) : null;

        /// <summary>Sends this account's due queued victories one at a time. Triggers: a new victory, opening Rankings,
        /// a (re)sign-in - never a timer loop.
        ///   Accepted / Duplicate (server holds it AND the board is in sync) -> removed; an accept unblocks replay-blocked runs.
        ///   Rejected (invalid)        -> removed (the UI says it could not be verified).
        ///   NeedsReplay               -> blocked until another victory of this account is accepted.
        ///   OutdatedClient            -> blocked (game update needed).
        ///   RetryLater                -> exponential backoff (30 s .. 6 h, server retry-after honoured), dropped after
        ///                                <see cref="SubmitMaxAttempts"/>; the flush stops so a dead network is not hammered.</summary>
        public void FlushSubmissions()
        {
            if (!IsOnline || _submitting || _profile == null)
            {
                return;
            }

            _profile.RemoveExpiredLeaderboardSubmissions(DateTime.UtcNow.AddDays(-MaxPendingAgeDays).Ticks);
            string playerId = _onlinePlayerId?.Invoke();
            if (string.IsNullOrEmpty(playerId) || !_profile.TryPeekLeaderboardSubmission(playerId, out RunRecordSnapshot run, DateTime.UtcNow.Ticks))
            {
                return; // not signed in (stays Pending) or nothing due for this account
            }

            _profile.ClaimLeaderboardSubmission(run.RunId, playerId);
            _submitting = true;
            _remote.Submit(new ScoreSubmission(run.RunId, run.LevelId, run.HpPercent, run.CombatSeconds, run.Score, run.UtcTicks), outcome =>
            {
                _submitting = false;
                switch (outcome.Status)
                {
                    case SubmissionStatus.Accepted:
                    case SubmissionStatus.Duplicate:
                        _profile.RemoveLeaderboardSubmission(run.RunId);
                        if (outcome.Status == SubmissionStatus.Accepted) _profile.UnblockLeaderboardSubmissions(playerId, "replay");
                        _cache.Clear(); // the next board read verifies the new entry on the server
                        _cacheTime.Clear();
                        FlushSubmissions();
                        return;
                    case SubmissionStatus.Rejected:
                        _profile.RemoveLeaderboardSubmission(run.RunId);
                        FlushSubmissions();
                        return;
                    case SubmissionStatus.NeedsReplay:
                        _profile.BlockLeaderboardSubmission(run.RunId, "replay:" + (outcome.RequiredLevelId ?? string.Empty));
                        FlushSubmissions(); // other runs (e.g. the missing earlier level) may still go through
                        return;
                    case SubmissionStatus.OutdatedClient:
                        _profile.BlockLeaderboardSubmission(run.RunId, "outdated");
                        return;
                    default:
                        _profile.DeferLeaderboardSubmission(run.RunId, DateTime.UtcNow.Ticks, outcome.RetryAfterSeconds,
                            SubmitBaseDelaySeconds, SubmitMaxDelaySeconds, SubmitMaxAttempts);
                        return;
                }
            });
        }

        // ------------------------------------------------------------------ queries

        /// <summary>Answers a board query. Personal boards answer immediately; online boards may answer on a later
        /// frame (drive <see cref="Tick"/> for timeouts). A new request replaces a pending one.</summary>
        public void Request(LeaderboardQuery query, bool forceRefresh, Action<LeaderboardPage> onDone)
        {
            if (onDone == null)
            {
                return;
            }

            switch (query.Category)
            {
                case LeaderboardCategory.Campaign:
                    onDone(BuildCampaignPage(query));
                    return;
                case LeaderboardCategory.LevelRecords:
                    onDone(BuildLevelPage(query));
                    return;
                case LeaderboardCategory.Friends:
                    // Real UGS friends + their real scores (FriendsLeaderboardProvider); unsupported without the service.
                    if (_friends.IsAvailable)
                    {
                        _friends.FetchFriendsBoard(query, onDone);
                        return;
                    }

                    onDone(new LeaderboardPage
                    {
                        Status = LeaderboardPageStatus.Unsupported,
                        Source = LeaderboardDataSource.Online,
                        Query = query,
                        Message = "Friends rankings need a social system, which this game does not have yet.",
                        FetchedUtc = DateTime.UtcNow,
                    });
                    return;
                case LeaderboardCategory.Seasonal:
                    // A server-run season board (get_galactic_season + galactic_season) is read exactly like Global.
                    if (_remote.HasSeasonBoard) break;
                    // Otherwise no seasonal board exists for this build: never query an id that was not created.
                    onDone(new LeaderboardPage
                    {
                        Status = LeaderboardPageStatus.Unsupported,
                        Source = LeaderboardDataSource.Online,
                        Query = query,
                        Message = "Galactic Seasons are coming soon.",
                        FetchedUtc = DateTime.UtcNow,
                    });
                    return;
            }

            // Global: online only
            string key = query.CacheKey;
            if (!forceRefresh && _cache.TryGetValue(key, out LeaderboardPage cached) && _cacheTime.TryGetValue(key, out float fetchedAt)
                && _clock - fetchedAt < _config.RefreshCooldownSeconds)
            {
                onDone(cached);
                return;
            }

            CancelPending();
            int id = ++_requestSerial;
            _pendingId = id;
            _pendingElapsed = 0f;
            _pendingQuery = query;
            _pendingCallback = onDone;
            _remote.FetchPage(query, page =>
            {
                if (_pendingId != id || _pendingCallback == null)
                {
                    return; // replaced or timed out: drop the late answer
                }

                Action<LeaderboardPage> callback = _pendingCallback;
                _pendingCallback = null;
                page ??= new LeaderboardPage { Status = LeaderboardPageStatus.NetworkError, Query = query };
                if ((page.Status == LeaderboardPageStatus.Ok || page.Status == LeaderboardPageStatus.Empty) && !page.IsCached)
                {
                    _cache[key] = page;
                    _cacheTime[key] = _clock;
                }

                callback(page);
            });
        }

        /// <summary>Advances request timeouts and cache ages. Call from the open screen's Update (unscaled time).</summary>
        public void Tick(float unscaledDeltaTime)
        {
            _clock += Mathf.Max(0f, unscaledDeltaTime);

            if (_pendingCallback == null || _config == null)
            {
                return;
            }

            _pendingElapsed += unscaledDeltaTime;
            if (_pendingElapsed < _config.RequestTimeoutSeconds)
            {
                return;
            }

            Action<LeaderboardPage> callback = _pendingCallback;
            _pendingCallback = null;
            _pendingId = 0;
            callback(new LeaderboardPage
            {
                Status = LeaderboardPageStatus.Timeout,
                Source = LeaderboardDataSource.Online,
                Query = _pendingQuery,
                Message = "The leaderboard server did not answer in time.",
                FetchedUtc = DateTime.UtcNow,
            });
        }

        public void CancelPending()
        {
            _pendingCallback = null;
            _pendingId = 0;
        }

        /// <summary>Total of the best run score of every level (personal campaign score).</summary>
        public int GetCampaignScore()
        {
            _bestScores.Clear();
            if (!IsAvailable || _levels == null)
            {
                return 0;
            }

            for (int i = 0; i < _levels.Count; i++)
            {
                LevelCatalogEntry entry = _levels.GetEntry(i);
                if (entry == null || string.IsNullOrEmpty(entry.LevelId)) continue;
                LevelRecordSnapshot r = _profile.GetLevelRecord(entry.LevelId);
                if (r.Exists) _bestScores.Add(r.BestScore);
            }

            return LeaderboardScoring.CampaignScore(_bestScores);
        }

        /// <summary>1-based number of the highest completed campaign level (0 = none).</summary>
        public int GetHighestLevelCleared()
        {
            if (_profile == null || _levels == null) return 0;
            int highest = 0;
            for (int i = 0; i < _levels.Count; i++)
            {
                LevelCatalogEntry entry = _levels.GetEntry(i);
                if (entry != null && !string.IsNullOrEmpty(entry.LevelId) && _profile.GetLevelProgress(entry.LevelId).IsCompleted)
                {
                    highest = i + 1;
                }
            }

            return highest;
        }

        public int LevelNumberOf(string levelId)
        {
            return _levels != null ? _levels.IndexOf(levelId) + 1 : 0;
        }

        /// <summary>Personal Campaign board: one row per level you have won (best score), plus your summary entry.</summary>
        public LeaderboardPage BuildCampaignPage(LeaderboardQuery query)
        {
            EnsureBackfill();
            var page = new LeaderboardPage { Source = LeaderboardDataSource.Personal, Query = query, FetchedUtc = DateTime.UtcNow };
            if (!IsAvailable || _levels == null)
            {
                page.Status = LeaderboardPageStatus.Empty;
                return page;
            }

            int wins = 0, perfect = 0, bosses = 0;
            long firstAchieved = 0;
            for (int i = 0; i < _levels.Count; i++)
            {
                LevelCatalogEntry entry = _levels.GetEntry(i);
                if (entry == null || string.IsNullOrEmpty(entry.LevelId)) continue;
                LevelRecordSnapshot r = _profile.GetLevelRecord(entry.LevelId);
                if (!r.Exists) continue;
                wins += r.Wins;
                perfect += r.PerfectClears;
                bosses += r.BossKills;
                if (r.BestAchievedUtcTicks > firstAchieved) firstAchieved = r.BestAchievedUtcTicks;
                page.Entries.Add(new LeaderboardEntry
                {
                    Kind = LeaderboardEntryKind.PersonalLevel,
                    PublicId = entry.LevelId,
                    DisplayName = _profile.DisplayName,
                    AvatarId = _profile.AvatarId,
                    Score = r.BestScore,
                    HpPercent = r.BestHpPercent,
                    CombatSeconds = r.BestCombatSeconds,
                    AchievedUtcTicks = r.BestAchievedUtcTicks,
                    Wins = r.Wins,
                    PerfectClears = r.PerfectClears,
                    BossKills = r.BossKills,
                    LevelId = entry.LevelId,
                    LevelNumber = i + 1,
                    IsCurrentPlayer = true,
                });
            }

            LeaderboardScoring.SortAndRank(page.Entries, LeaderboardScoring.CompareRuns);
            page.TotalCount = page.Entries.Count;
            page.Status = page.Entries.Count > 0 ? LeaderboardPageStatus.Ok : LeaderboardPageStatus.Empty;
            page.PlayerEntry = new LeaderboardEntry
            {
                Rank = 0, // not ranked against anyone offline
                Kind = LeaderboardEntryKind.Player,
                PublicId = "me",
                DisplayName = _profile.DisplayName,
                AvatarId = _profile.AvatarId,
                Score = GetCampaignScore(),
                HighestLevelCleared = GetHighestLevelCleared(),
                PerfectClears = perfect,
                Wins = wins,
                BossKills = bosses,
                AchievedUtcTicks = firstAchieved,
                IsCurrentPlayer = true,
            };
            ApplyPaging(page, query);
            return page;
        }

        /// <summary>Personal Level Records board: your best runs on one level.</summary>
        public LeaderboardPage BuildLevelPage(LeaderboardQuery query)
        {
            EnsureBackfill();
            var page = new LeaderboardPage { Source = LeaderboardDataSource.Personal, Query = query, FetchedUtc = DateTime.UtcNow };
            if (!IsAvailable || string.IsNullOrEmpty(query.LevelId))
            {
                page.Status = LeaderboardPageStatus.Empty;
                return page;
            }

            _profile.GetLeaderboardRuns(query.LevelId, _runs);
            int number = LevelNumberOf(query.LevelId);
            for (int i = 0; i < _runs.Count; i++)
            {
                RunRecordSnapshot r = _runs[i];
                page.Entries.Add(new LeaderboardEntry
                {
                    Kind = LeaderboardEntryKind.PersonalRun,
                    PublicId = r.RunId,
                    DisplayName = _profile.DisplayName,
                    AvatarId = _profile.AvatarId,
                    Score = r.Score,
                    HpPercent = r.HpPercent,
                    CombatSeconds = r.CombatSeconds,
                    AchievedUtcTicks = r.UtcTicks,
                    PerfectClears = r.HpPercent >= 100 ? 1 : 0,
                    BossKills = r.BossDefeated ? 1 : 0,
                    LevelId = r.LevelId,
                    LevelNumber = number,
                    IsCurrentPlayer = true,
                });
            }

            LeaderboardScoring.SortAndRank(page.Entries, LeaderboardScoring.CompareRuns);
            page.TotalCount = page.Entries.Count;
            page.Status = page.Entries.Count > 0 ? LeaderboardPageStatus.Ok : LeaderboardPageStatus.Empty;
            if (page.Entries.Count > 0)
            {
                page.PlayerEntry = new LeaderboardEntry();
                page.PlayerEntry.CopyFrom(page.Entries[0]);
            }

            ApplyPaging(page, query);
            return page;
        }

        private static void ApplyPaging(LeaderboardPage page, LeaderboardQuery query)
        {
            if (query.Offset <= 0 && page.Entries.Count <= query.Count)
            {
                return;
            }

            int start = Mathf.Min(query.Offset, page.Entries.Count);
            int count = Mathf.Min(query.Count, page.Entries.Count - start);
            List<LeaderboardEntry> slice = page.Entries.GetRange(start, count);
            page.Entries.Clear();
            page.Entries.AddRange(slice);
        }

        /// <summary>The public profile of the current player (offline: from personal records only).</summary>
        public PlayerPublicProfile GetCurrentPlayerProfile()
        {
            var profile = new PlayerPublicProfile { IsCurrentPlayer = true, IsOffline = !IsOnline };
            if (!IsAvailable)
            {
                return profile;
            }

            LeaderboardPage campaign = BuildCampaignPage(new LeaderboardQuery(LeaderboardCategory.Campaign, null, 0, 100));
            LeaderboardEntry me = campaign.PlayerEntry;
            profile.DisplayName = _profile.DisplayName;
            profile.AvatarId = _profile.AvatarId;
            profile.CampaignScore = me != null ? me.Score : 0;
            profile.HighestLevelCleared = me != null ? me.HighestLevelCleared : 0;
            profile.TotalWins = me != null ? me.Wins : 0;
            profile.PerfectClears = me != null ? me.PerfectClears : 0;
            profile.BossKills = me != null ? me.BossKills : 0;
            profile.AchievementsUnlocked = _achievementCount != null ? _achievementCount() : 0;
            profile.HasPublicData = campaign.Entries.Count > 0;
            profile.BestRecords.AddRange(campaign.Entries);
            return profile;
        }

        // ------------------------------------------------------------------ season rewards

        /// <summary>Pays a season rank reward once - only for a closed season and a server-verified final rank. Never
        /// callable meaningfully offline (no verified result exists).</summary>
        public SeasonRewardClaimResult TryClaimSeasonReward(VerifiedSeasonResult result, MetaItemCatalog items, List<GrantedObjectiveReward> granted)
        {
            granted?.Clear();
            if (!IsAvailable)
            {
                return SeasonRewardClaimResult.Unavailable;
            }

            if (!result.ServerVerified || string.IsNullOrWhiteSpace(result.SeasonId))
            {
                return SeasonRewardClaimResult.NotVerified;
            }

            if (!result.SeasonClosed)
            {
                return SeasonRewardClaimResult.SeasonNotClosed;
            }

            RankRewardTier tier = _config.FindRewardTier(result.FinalRank);
            if (tier == null)
            {
                return SeasonRewardClaimResult.NoRewardForRank;
            }

            string key = "season:" + result.SeasonId;
            if (_profile.IsSeasonRewardClaimed(key))
            {
                return SeasonRewardClaimResult.AlreadyClaimed;
            }

            if (!RewardBundleGranter.Validate(tier.Rewards, items, out string error))
            {
                Debug.LogError("[LeaderboardService] Season reward not paid: " + error);
                return SeasonRewardClaimResult.InvalidReward;
            }

            if (RewardBundleGranter.NeedsServerWallet(_profile, tier.Rewards))
            {
                Debug.LogWarning("[LeaderboardService] Season reward kept claimable: its Gems need the server wallet.");
                return SeasonRewardClaimResult.InvalidReward; // nothing marked, nothing lost
            }

            _profile.BeginBatch();
            try
            {
                if (!_profile.TryMarkSeasonRewardClaimed(key))
                {
                    return SeasonRewardClaimResult.AlreadyClaimed;
                }

                RewardBundleGranter.Grant(_profile, tier.Rewards, granted);
                return SeasonRewardClaimResult.Success;
            }
            finally
            {
                _profile.EndBatch();
            }
        }
    }
}
