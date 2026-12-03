using System;
using System.Collections.Generic;
using AlienDefense.Core;
using AlienDefense.Leaderboards;
using AlienDefense.Missions;
using AlienDefense.Save;
using AlienDefense.UI.Localization;
using UnityEngine;

namespace AlienDefense.UI.Leaderboard
{
    /// <summary>Drives GALACTIC RANKINGS (V2). PERSONAL: this device's own verified records, labelled offline, with
    /// level thumbnails (never the same avatar repeated as if they were other players), previous best / improvement /
    /// last win, and a per-level history. GLOBAL: whatever the remote adapter returns - in this build the honest
    /// "GLOBAL NETWORK NOT CONNECTED" state, the season card ("not started", no fake countdown) and the proposed rank
    /// tiers. FRIENDS stays hidden until a real friends service exists. The commander profile edits the nickname
    /// (existing validation) and the public / private visibility (saved locally, sync state shown honestly).</summary>
    public sealed partial class LeaderboardPresenter : MonoBehaviour
    {
        [SerializeField] private LeaderboardPanelView _view;
        [SerializeField] private Sprite[] _avatars = Array.Empty<Sprite>();
        [SerializeField] private Sprite _perfectBadge;
        [Tooltip("Galactic Missions honor artwork (same catalog as the Missions screen): Commander Profile honor badges.")]
        [SerializeField] private AlienDefense.UI.Missions.MissionArtworkCatalog _honorArt;
        [SerializeField] private Sprite _bossBadge;
        [SerializeField] private string[] _levelNames = Array.Empty<string>();

        [Tooltip("Honor emblems shown on the profile (group id -> sprite).")]
        [SerializeField] private string[] _emblemGroups = Array.Empty<string>();
        [SerializeField] private Sprite[] _emblems = Array.Empty<Sprite>();

        private static readonly Color OfflineColor = new Color(1f, 0.83f, 0.36f, 1f);
        private static readonly Color DisconnectedColor = new Color(1f, 0.35f, 0.42f, 1f);
        private static readonly Color OnlineColor = new Color(0.22f, 0.95f, 0.32f, 1f);

        private static readonly Color SyncingColor = new Color(0.36f, 0.86f, 1f, 1f);
        private static readonly Color SeasonColor = new Color(0.78f, 0.55f, 1f, 1f);
        private static readonly Color EmptyColor = new Color(1f, 0.83f, 0.36f, 1f);

        private readonly List<LeaderboardEntry> _personal = new List<LeaderboardEntry>(8);
        private readonly List<LeaderboardEntry> _global = new List<LeaderboardEntry>(64);
        private readonly List<LeaderboardEntry> _top = new List<LeaderboardEntry>(100);
        private readonly List<LeaderboardEntry> _around = new List<LeaderboardEntry>(5);
        private AlienDefense.Online.Authentication.IPlayerAuthenticationService _auth;
        private AlienDefense.Online.Identity.IPlayerDisplayNameService _names;
        private AlienDefense.Online.Friends.GalacticFriendsService _friendsService;
        private GalacticAlliancePresenter _alliance;

        /// <summary>Social (where enabled): opens the public profile of a ranked commander by unique handle; false = cannot.</summary>
        public Func<string, string, bool> PublicProfileOpener { get; set; }

        /// <summary>Social (where enabled): the ALLIANCE button opens the Friends Center instead of the old alliance popup.</summary>
        public Action FriendsCenterOpener { get; set; }

        private void HandleAllianceClicked()
        {
            if (FriendsCenterOpener != null)
            {
                Close(); // one menu popup at a time
                FriendsCenterOpener();
                return;
            }

            _alliance?.Open();
        }

        private void HandleGlobalEntry(LeaderboardEntry entry)
        {
            if (entry == null) return;
            if (entry.IsCurrentPlayer) ShowProfile(entry);
            else if (PublicProfileOpener != null && PublicProfileOpener(entry.Handle, entry.DisplayName)) { }
            else if (_category == LeaderboardCategory.Friends) OpenDossier(entry);
        }

        private void HandleGlobalPodium(int place)
        {
            if (SocialBoardActive) HandleSocialEntry(place);
            else if (place >= 0 && place < _top.Count) HandleGlobalEntry(_top[place]);
        }

        /// <summary>New allies / removed allies: reload the Friends ranking when the alliance popup closes.</summary>
        private void HandleAllianceClosed()
        {
            if (_destroyed || _view == null || !_view.IsOpen) return;
            if (_category == LeaderboardCategory.Friends) Load(true);
        }
        private int _globalLimit;
        private bool _podiumShown;
        private bool _destroyed;
        private readonly List<string> _groups = new List<string>(12);
        private readonly List<MissionStatus> _tiers = new List<MissionStatus>(4);
        private LeaderboardService _service;
        private MissionService _missions;
        private PlayerProfileService _profile;
        private LevelCatalog _levels;
        private TextLocalizer _loc;
        private LeaderboardCategory _category = LeaderboardCategory.Campaign;

        /// <summary>Friends tab: false = All-Time board, true = current season board (only offered while seasons are live).</summary>
        private bool _friendsSeason;
        private int _globalTotal;
        private bool _loadingMore;
        private LeaderboardEntry _player;
        private string _newBestLevel;

        public bool IsAvailable => _service != null && _service.IsAvailable && _view != null;

        public void Initialize(ApplicationServices services)
        {
            _service = services != null ? services.Leaderboard : null;
            _missions = services != null ? services.Missions : null;
            _profile = services != null ? services.PlayerProfileService : null;
            _levels = services != null ? services.LevelCatalog : null;
            _loc = services != null ? services.Localization : null;
            if (_view == null) return;

            _auth = services != null ? services.PlayerAuthentication : null;
            if (_auth != null)
            {
                _auth.StateChanged += HandleAuthState;
                _auth.PlayerIdChanged += HandlePlayerIdChanged;
            }

            _names = services != null ? services.PlayerNames : null;
            _friendsService = services != null ? services.Friends : null;
            if (_names != null) _names.NameChanged += HandleNameChanged;

            _view.CloseClicked += Close;
            _view.TabClicked += HandleTab;
            if (_view.Alliance != null && _friendsService != null)
            {
                _alliance = new GalacticAlliancePresenter(_view.Alliance, _friendsService, T);
                _alliance.Closed += HandleAllianceClosed;
                _view.AllianceClicked += HandleAllianceClicked;
            }

            InitializeSeasonExtras(services);
            _view.SetAllianceButtonVisible(false);
            _view.SetFriendsFilter(false, null);
            _view.FriendsFilterClicked += HandleFriendsFilter;
            _view.RefreshClicked += () => Load(true);
            _view.RetryClicked += HandleRetry;
            _view.StickyClicked += () => ShowProfile(_player);
            if (_view.PersonalList != null) _view.PersonalList.RowClicked += HandlePersonalRow;
            if (_view.PersonalPodium != null) _view.PersonalPodium.SlotClicked += HandlePersonalRow;
            if (_view.GlobalPodium != null) _view.GlobalPodium.SlotClicked += HandleGlobalPodium;
            if (_view.GlobalList != null)
            {
                // Own row -> own profile; another commander -> their public profile (Social, where enabled); without Social only
                // allies on the FRIENDS tab open the old dossier.
                _view.GlobalList.RowClicked += i =>
                {
                    if (SocialBoardActive) HandleSocialEntry(i);
                    else if (i >= 0 && i < _global.Count) HandleGlobalEntry(_global[i]);
                };
                _view.GlobalList.NearEnd += () =>
                {
                    if (SocialBoardActive) HandleSocialNearEnd();
                    else HandleNearEnd();
                };
            }

            if (_view.Commander != null)
            {
                _view.Commander.Clicked += () => ShowProfile(null);
                _view.Commander.EditClicked += () => ShowProfile(null);
            }

            if (_view.ProfilePopup != null)
            {
                _view.ProfilePopup.NameSubmitted += HandleNameSubmitted;
                _view.ProfilePopup.NameEdited += HandleNameEdited;
                _view.ProfilePopup.VisibilityChosen += HandleVisibility;
            }

            _view.gameObject.SetActive(false);
        }

        public void Open()
        {
            if (!IsAvailable) return;
            _category = LeaderboardCategory.Campaign;
            _view.Show();
            _loc?.Apply(_view.transform);
            _view.SetTabLabel(LeaderboardCategory.Campaign, T("rank.tab.personal", "PERSONAL"));
            _view.SetTabLabel(LeaderboardCategory.Global, T("rank.tab.global", "GLOBAL"));
            _view.SetTabLabel(LeaderboardCategory.Friends, T("rank.tab.friends", "FRIENDS"));
            _view.SetTabLabel(LeaderboardCategory.Seasonal, T("rank.tab.season", "SEASON"));
            _view.SetTabVisible(LeaderboardCategory.Friends, _service.FriendsAvailable);
            _podiumShown = false;
            BindHelp();
            for (int i = 0; i < _view.TierLabelCount; i++) _view.SetTierName(i, T("season.tier." + (i + 1), SeasonRules.DisplayName((SeasonRankTier)(i + 1))));
            _newBestLevel = _service.RecentPersonalBestLevelId;
            Load(false);

            // Quietly fetch the player's own online entry (cache / throttle apply) so PERSONAL can show what the server
            // has; also a moment to resend any Pending victory.
            if (_service.IsOnlineReadAvailable && _auth != null && _auth.IsAuthorized)
            {
                _service.Request(GlobalQuery(0), false, HandleBackgroundGlobal);
            }

            _service.FlushSubmissions();
        }

        public void Close()
        {
            _service?.CancelPending();
            if (_view == null) return;
            _view.SetRefreshBusy(false, T("rank.refresh", "REFRESH"), T("rank.refresh.busy", "SYNCING"));
            _view.Hide();
        }

        private void OnDestroy()
        {
            // Scene change while a request runs: the late answer must not touch destroyed UI.
            _destroyed = true;
            _service?.CancelPending();
            if (_auth != null)
            {
                _auth.StateChanged -= HandleAuthState;
                _auth.PlayerIdChanged -= HandlePlayerIdChanged;
            }

            if (_names != null) _names.NameChanged -= HandleNameChanged;
            DetachSeasonExtras();
            DetachSocialRankings();
            if (_alliance != null)
            {
                _alliance.Closed -= HandleAllianceClosed;
                _alliance.Dispose();
            }
        }

        /// <summary>A rename (here, in Profile or after sign-in) refreshes the own row label without a network call.</summary>
        private void HandleNameChanged()
        {
            if (_destroyed || _view == null) return;
            BindSticky();
        }

        private void HandleAuthState(AlienDefense.Online.Authentication.PlayerAuthState state)
        {
            // Signed in / lost the session while the board is open: show the matching state (one request at most -
            // the adapter throttles and the service cache absorbs repeats).
            if (!_destroyed && _view != null && _view.IsOpen && _category == LeaderboardCategory.Global) Load(false);
        }

        private void HandlePlayerIdChanged(string playerId)
        {
            if (_destroyed || _service == null) return;
            _service.InvalidateOnlineCache();
            _top.Clear();
            _around.Clear();
            _global.Clear();
            _player = null;
            _onlineMe = null;
            _onlineMeKnown = false;
            _podiumShown = false;
            if (_view != null && _view.IsOpen && _category == LeaderboardCategory.Global) Load(true);
        }

        private void HandleRetry()
        {
            // Offline because the player is not signed in: ask the existing auth service to reconnect (it reports
            // back through StateChanged); otherwise retry the board itself.
            if (_auth != null && !_auth.IsAuthorized)
            {
                if (!_auth.IsBusy) _ = _auth.RetryAsync();
                ShowGlobalWaiting();
                return;
            }

            Load(true);
        }

        public bool TryHandleBack()
        {
            if (_view == null || !_view.IsOpen) return false;
            if (_view.ProfilePopup != null && _view.ProfilePopup.IsOpen) { _view.ProfilePopup.Hide(); return true; }
            if (_view.HistoryPopup != null && _view.HistoryPopup.IsOpen) { _view.HistoryPopup.Hide(); return true; }
            if (_view.IsHelpOpen) { _view.SetHelpVisible(false); return true; }
            if (_alliance != null && _alliance.TryHandleBack()) return true;
            Close();
            return true;
        }

        private void Update()
        {
            if (_view != null && _view.IsOpen && _service != null && _service.IsRequestPending) _service.Tick(Time.unscaledDeltaTime);
        }

        private string T(string key, string fallback) => _loc != null ? _loc.Get(key, fallback) : fallback;
        private string F(string key, string fallback, params object[] args)
        {
            if (_loc != null) return _loc.Format(key, fallback, args);
            try { return string.Format(fallback, args); } catch (FormatException) { return fallback; }
        }

        // ------------------------------------------------------------------ loading

        private void HandleTab(LeaderboardCategory category)
        {
            if (category == _category) return;
            _category = category;
            Load(false);
        }

        private void Load(bool force)
        {
            if (!IsAvailable) return;
            _view.SetSelectedTab(_category);
            UpdateRankSelector();
            _view.SetAllianceButtonVisible(_category == LeaderboardCategory.Friends && _alliance != null);
            _view.SetSeasonButtonsVisible(_category == LeaderboardCategory.Seasonal && _season.HasValue);
            if (!FriendsSeasonOffered) _friendsSeason = false;
            // V5: with the rank selector the SEASON choice is a TIME PERIOD chip - the old filter button would repeat ALL-TIME
            _view.SetFriendsFilter(_category == LeaderboardCategory.Friends && FriendsSeasonOffered && _socialRanks == null,
                _friendsSeason ? T("alliance.filter.season", "SEASON") : T("alliance.filter.alltime", "ALL-TIME"));
            if (_category == LeaderboardCategory.Campaign)
            {
                string sync = SyncStatusText(out Color syncColor);
                _view.SetConnection(sync ?? T("rank.status.personal", "PERSONAL RECORDS  -  THIS DEVICE"), sync != null ? syncColor : OfflineColor);
                LoadPersonal();
                return;
            }

            if (_category == LeaderboardCategory.Seasonal)
            {
                LoadSeason(force);
                return;
            }

            if (_category == LeaderboardCategory.Friends) LoadAllyCards(); // the allies' current avatars / frames

            if (SocialBoardActive)
            {
                _view.SetFriendsFilter(false, null); // the period selector replaces the season filter here
                LoadSocialBoard(force);
                return;
            }

            LoadGlobal(force);
        }

        private static readonly Color SyncedColor = new Color(0.45f, 1f, 0.55f, 1f);

        /// <summary>Score-sync status of THIS account, from the real queue state and the last server answer; null = nothing
        /// to report (submission off, or nothing pending and no answer yet this session).</summary>
        private string SyncStatusText(out Color color)
        {
            color = SyncingColor;
            if (_service == null || !_service.IsOnline) return null;
            string blocked = _service.FirstBlockedReason;
            if (!string.IsNullOrEmpty(blocked))
            {
                color = OfflineColor;
                if (blocked.StartsWith("replay", StringComparison.Ordinal))
                {
                    int colon = blocked.IndexOf(':');
                    int level = colon >= 0 ? _service.LevelNumberOf(blocked.Substring(colon + 1)) : 0;
                    return level > 0 ? F("rank.sync.replay", "WIN LEVEL {0} AGAIN TO VERIFY YOUR NEXT RECORD", level)
                        : T("rank.sync.replayany", "REPLAY EARLIER LEVELS IN ORDER TO VERIFY RECORDS");
                }

                return T("rank.sync.outdated", "UPDATE THE GAME TO SYNC YOUR SCORE");
            }

            if (_service.PendingSubmissionCount > 0)
            {
                bool online = _auth != null && _auth.IsAuthorized;
                color = online ? SyncingColor : OfflineColor;
                return online ? T("rank.sync.syncing", "SYNCHRONIZING BATTLE RECORDS") : T("rank.sync.offline", "OFFLINE  -  SCORE WILL SYNC LATER");
            }

            SubmissionOutcome? last = _service.LastSubmissionOutcome;
            if (last.HasValue && last.Value.Status == SubmissionStatus.Accepted)
            {
                color = SyncedColor;
                return T("rank.sync.updated", "GALACTIC SCORE UPDATED");
            }

            if (last.HasValue && last.Value.Status == SubmissionStatus.Rejected)
            {
                color = DisconnectedColor;
                return T("rank.sync.rejected", "BATTLE RECORD COULD NOT BE VERIFIED");
            }

            return null;
        }

        private LeaderboardQuery GlobalQuery(int offset) =>
            new LeaderboardQuery(_category == LeaderboardCategory.Seasonal || _category == LeaderboardCategory.Friends ? _category : LeaderboardCategory.Global,
                _category == LeaderboardCategory.Friends && _friendsSeason ? AlienDefense.Online.Friends.FriendsLeaderboardProvider.SeasonFilter : null,
                offset, _service.Config != null ? _service.Config.PageSize : 50);

        /// <summary>The season filter exists only where the season backend is live (development today).</summary>
        private bool FriendsSeasonOffered => _service != null && _service.HasSeasonBoard;

        private void HandleFriendsFilter()
        {
            if (_category != LeaderboardCategory.Friends || !FriendsSeasonOffered) return;
            _friendsSeason = !_friendsSeason;
            Load(false);
        }

        /// <summary>Global: a valid cached answer (if any) is shown at once, clearly marked as syncing, then the fresh
        /// answer replaces it. The Refresh button stays disabled while the request runs.</summary>
        private void LoadGlobal(bool force)
        {
            LeaderboardQuery query = GlobalQuery(0);
            _loadingMore = false;
            if (_service.IsOnlineReadAvailable && _service.TryGetCachedOnlinePage(query, out LeaderboardPage cached)
                && (cached.Status == LeaderboardPageStatus.Ok || cached.Status == LeaderboardPageStatus.Empty) && cached.Entries.Count > 0)
            {
                ShowGlobalBoard(cached, true);
            }
            else
            {
                _top.Clear();
                _around.Clear();
                _global.Clear();
                _globalTotal = 0;
                ShowGlobalWaiting();
            }

            if (_service.IsOnlineReadAvailable)
            {
                _view.SetRefreshBusy(true, T("rank.refresh", "REFRESH"), T("rank.refresh.busy", "SYNCING"));
            }

            _service.Request(query, force, HandleGlobalPage);
        }

        private void ShowGlobalWaiting()
        {
            bool signingIn = _auth != null && !_auth.IsAuthorized && (_auth.State == AlienDefense.Online.Authentication.PlayerAuthState.Initializing
                || _auth.State == AlienDefense.Online.Authentication.PlayerAuthState.SigningIn || _auth.IsBusy);
            _view.SetConnection(T("rank.status.syncing", "SYNCING GALACTIC DATA"), SyncingColor);
            _view.SetSync(null, SyncingColor);
            _view.SetGlobalState(signingIn ? T("rank.global.signingin", "CONNECTING TO GALACTIC NETWORK") : T("rank.global.connecting", "SCANNING GALACTIC NETWORK"),
                signingIn ? T("rank.global.signinmsg", "Signing in to Unity Gaming Services...") : string.Empty, true, false, false);
        }

        /// <summary>The player's own ONLINE entry from the last real answer (null = unranked); _onlineMeKnown = false
        /// when no online answer exists in this session (then nothing online is claimed).</summary>
        private LeaderboardEntry _onlineMe;
        private bool _onlineMeKnown;

        private void RememberOnlineMe(LeaderboardPage page)
        {
            if (page == null || page.Query.Offset != 0 || page.Source != LeaderboardDataSource.Online) return;
            if (page.Status != LeaderboardPageStatus.Ok && page.Status != LeaderboardPageStatus.Empty) return;
            _onlineMe = page.PlayerEntry;
            _onlineMeKnown = true;
        }

        private void HandleBackgroundGlobal(LeaderboardPage page)
        {
            if (_destroyed || page == null || _view == null || !_view.IsOpen) return;
            if (page.IsCached || page.Status == LeaderboardPageStatus.Cancelled) return;
            RememberOnlineMe(page);
            if (_category == LeaderboardCategory.Campaign && _onlineMeKnown) LoadPersonal(false);
        }

        private void LoadPersonal(bool pop = true)
        {
            if (!_onlineMeKnown && _service.TryGetCachedOnlinePage(GlobalQuery(0), out LeaderboardPage cachedOnline)) RememberOnlineMe(cachedOnline);
            LeaderboardPage page = _service.BuildCampaignPage(new LeaderboardQuery(LeaderboardCategory.Campaign, null, 0, 50));
            _personal.Clear();
            _personal.AddRange(page.Entries);
            _player = page.PlayerEntry;
            _view.SetPersonalTitles(T("rank.personal.podium", "TOP 3 PERSONAL LEVEL RECORDS"), T("rank.personal.list2", "YOUR LEVEL RECORDS  (THIS DEVICE)"));

            // commander card: the big score is this device's record; the last line says what the SERVER has.
            LeaderboardEntry me = page.PlayerEntry;
            string best;
            if (_onlineMeKnown && _onlineMe != null && _onlineMe.Rank > 0)
            {
                best = F("rank.personal.online", "ONLINE RANK  {0:N0}  -  #{1:N0}", _onlineMe.Score, _onlineMe.Rank); // the SERVER board (all devices)
            }
            else if (_onlineMeKnown)
            {
                best = T("rank.personal.onlineunranked", "ONLINE RANK  -  not ranked yet");
            }
            else
            {
                best = _personal.Count > 0
                    ? F("rank.personal.best", "Best: Level {0}  {1:N0} pts", _personal[0].LevelNumber, _personal[0].Score)
                    : T("rank.personal.nobest", "Best: no record yet");
            }
            _view.Commander?.Bind(Avatar(_profile != null ? _profile.AvatarId : 0), _names != null ? PublicName : _profile != null ? _profile.DisplayName : "Commander",
                _service.IsPublic ? T("rank.visibility.public", "PUBLIC") : T("rank.visibility.private", "PRIVATE"), _service.IsPublic,
                T("rank.campaignscore.device", "DEVICE SCORE"), me != null ? me.Score : 0,
                F("rank.highest", "Level {0} cleared", me != null ? me.HighestLevelCleared : 0),
                F("rank.perfects", "{0} Perfect Clears", me != null ? me.PerfectClears : 0), best);

            if (page.Status != LeaderboardPageStatus.Ok)
            {
                _view.SetPersonalEmpty(T("rank.personal.empty", "No records yet - win a campaign level to start your Personal Records."));
                return;
            }

            _view.SetPersonalEmpty(null);
            LeaderboardPodiumView podium = _view.PersonalPodium;
            if (podium != null)
            {
                for (int place = 0; place < 3; place++)
                {
                    if (place < _personal.Count)
                    {
                        LeaderboardEntry e = _personal[place];
                        podium.SetSlot(place, Thumbnail(e.LevelId), F("rank.levelshort", "LEVEL {0}", e.LevelNumber), e.Score.ToString("N0"), e.HpPercent + "% HP");
                    }
                    else
                    {
                        podium.SetEmpty(place);
                    }
                }

                podium.SetCrownVisible(_personal.Count > 0);
                if (pop) podium.PlayPop();
            }

            _view.PersonalList?.SetData(_personal.Count, BindPersonalRow, pop);
        }

        private void BindPersonalRow(LeaderboardRowView row, int index)
        {
            if (index < 0 || index >= _personal.Count) return;
            LeaderboardEntry e = _personal[index];
            string name = F("rank.levelname", "Level {0} - {1}", e.LevelNumber, LevelName(e.LevelNumber));
            // One line - the most important achievement. Previous best, server best and last win live in the level
            // history popup (tap the card) so the list stays readable.
            string wins = e.Wins == 1 ? T("rank.row.win1", "1 win") : F("rank.row.wins", "{0} wins", e.Wins);
            string detail = e.HpPercent >= 100
                ? T("rank.row.perfectclear", "Perfect Clear") + "  -  " + wins
                : F("rank.row.hpbest", "{0}% HP best", e.HpPercent) + "  -  " + wins;
            row.Bind(index, e, Thumbnail(e.LevelId), name, detail, e.HpPercent >= 100 ? _perfectBadge : e.BossKills > 0 ? _bossBadge : null, false);
            row.SetExtra(null, e.LevelId == _newBestLevel);
        }

        private void HandlePersonalRow(int index)
        {
            if (index < 0 || index >= _personal.Count || _view.HistoryPopup == null) return;
            LeaderboardEntry e = _personal[index];
            LevelRecordSnapshot rec = _profile.GetLevelRecord(e.LevelId);
            _view.HistoryPopup.Show(Thumbnail(e.LevelId), F("rank.levelname", "Level {0} - {1}", e.LevelNumber, LevelName(e.LevelNumber)).ToUpperInvariant());
            // the four values are stored independently (best score, best HP, ...): shown as separate cards, never as one run
            _view.HistoryPopup.SetStats(rec.BestScore.ToString("N0"), rec.BestHpPercent + "%", rec.Wins.ToString("N0"), rec.PerfectClears.ToString("N0"));
            _view.HistoryPopup.SetProvenance(RecordProvenance(e.LevelId, rec));
            LeaderboardPage runs = _service.BuildLevelPage(new LeaderboardQuery(LeaderboardCategory.LevelRecords, e.LevelId, 0, 10));
            int i = 0;
            for (; i < runs.Entries.Count && i < _view.HistoryPopup.RowCount; i++)
            {
                LeaderboardEntry r = runs.Entries[i];
                bool legacy = LeaderboardService.IsLegacyRun(r);
                string when = legacy ? T("rank.history.earlier", "Earlier victory (before records)")
                    : new DateTime(r.AchievedUtcTicks, DateTimeKind.Utc).ToLocalTime().ToString("dd MMM yyyy  HH:mm");
                string detail = F("rank.history.hp", "{0}% base HP", r.HpPercent)
                    + (legacy ? string.Empty : "  -  " + F("rank.history.time", "{0}:{1:00} battle", r.CombatSeconds / 60, r.CombatSeconds % 60));
                _view.HistoryPopup.SetRun(i, r.Rank, when, detail, r.Score.ToString("N0"), r.HpPercent >= 100);
                _view.HistoryPopup.SetRow(i, "#" + r.Rank + "  " + when + "   " + r.Score.ToString("N0") + "   " + detail); // legacy text layout only
            }

            for (; i < _view.HistoryPopup.RowCount; i++)
            {
                _view.HistoryPopup.SetRun(i, 0, null, null, null, false);
                _view.HistoryPopup.SetRow(i, null);
            }

            _view.HistoryPopup.SetEmpty(runs.Entries.Count == 0 ? T("rank.history.empty", "No runs recorded yet.") : null);
            _view.HistoryPopup.FitToContent();
        }

        /// <summary>Where this level's record comes from - only what is really stored (no invented dates or evidence).</summary>
        private string RecordProvenance(string levelId, LevelRecordSnapshot rec)
        {
            var parts = new List<string>(3);
            if (rec.PreviousBestScore > 0) parts.Add(F("rank.history.prev", "Previous best {0:N0}  (+{1:N0})", rec.PreviousBestScore, rec.BestScore - rec.PreviousBestScore));
            if (_onlineMe != null && _onlineMe.ServerLevelBests != null && _onlineMe.ServerLevelBests.TryGetValue(levelId, out int serverBest))
                parts.Add(F("rank.row.server", "Server best {0:N0}", serverBest));
            else if (rec.LastWinUtcTicks <= 0) parts.Add(T("rank.row.earlier", "Recorded from earlier campaign progress"));
            return parts.Count == 0 ? null : string.Join("\n", parts);
        }

        private SeasonInfo? _season;

        /// <summary>Seasonal tab. A season exists only when the SERVER says so (get_galactic_season, server clock): then the
        /// tab shows the season board like Global, with the countdown and the player's tier. Otherwise "coming soon".</summary>
        private void LoadSeason(bool force)
        {
            if (force) _service.InvalidateSeason();
            _view.SetConnection(T("rank.status.season.loading", "GALACTIC SEASON  -  SYNCING"), SeasonColor);
            _service.RequestCurrentSeason(season =>
            {
                if (_destroyed || _view == null || _category != LeaderboardCategory.Seasonal) return;
                // State from the server answer only (Upcoming / Active / Closing / Finalizing / Archived), or why there is
                // none (not released in this build, offline, no answer). Never a fake season or countdown.
                bool online = _auth == null || _auth.IsAuthorized;
                _seasonState = SeasonScreenModel.StateOf(_service.HasSeasonBoard, online, season, DateTime.UtcNow);
                _seasonAnswer = season;
                bool live = _seasonState == SeasonScreenState.Active || _seasonState == SeasonScreenState.Closing;
                _season = live ? season : null;
                _view.SeasonLive = live;
                if (!live && _view.SeasonTiersShown) _view.SetSeasonTiersShown(false);
                _view.SetSeasonButtonsVisible(live);
                _view.SetSelectedTab(LeaderboardCategory.Seasonal);
                if (live)
                {
                    if (_view.SeasonTiersShown) BindSeasonPage(true);
                    LoadGlobal(force);
                }
                else
                {
                    _view.SetConnection(SeasonConnectionLine(_seasonState), SeasonColor);
                    BindSeasonPage(true);
                }
            });
        }

        private void HandleGlobalPage(LeaderboardPage page)
        {
            if (_destroyed || page == null || _view == null || !_view.IsOpen || page.Query.Category != _category || SocialBoardActive) return;
            if (page.Status == LeaderboardPageStatus.Cancelled) return; // previous player id: a reload is already queued
            bool append = page.Query.Offset > 0;
            _loadingMore = false;
            if (!append) _view.SetRefreshBusy(false, T("rank.refresh", "REFRESH"), T("rank.refresh.busy", "SYNCING"));

            // "Live" only when the answer is fresh AND the player is still signed in: a page from the 15 s service
            // cache must not be labelled LIVE after the connection dropped.
            LeaderboardPageStatus status = page.Status;
            bool data = status == LeaderboardPageStatus.Ok || status == LeaderboardPageStatus.Empty;
            bool signedOut = _auth != null && !_auth.IsAuthorized && page.Source == LeaderboardDataSource.Online;
            bool notLive = data && (page.IsCached || signedOut);
            LeaderboardPageStatus reason = page.IsCached ? page.CachedReason : LeaderboardPageStatus.NotSignedIn;

            if (data && (page.Entries.Count > 0 || append))
            {
                ShowGlobalBoard(page, false, notLive, reason);
                // Promotion check: fresh SERVER page of the season board only (never a cached / offline page).
                if (!append && _category == LeaderboardCategory.Seasonal && !notLive) CheckPromotion(page.PlayerEntry);
                return;
            }

            if (append) return; // a failed "load more" keeps the rows already shown
            if (notLive) status = reason; // empty + not live = the offline / error state, never "NO RANKINGS YET"

            switch (status)
            {
                case LeaderboardPageStatus.NotConnected:
                    _view.SetConnection(T("rank.status.notconnected", "GLOBAL NETWORK NOT CONNECTED"), DisconnectedColor);
                    _view.SetGlobalState(T("rank.global.title", "GLOBAL NETWORK NOT CONNECTED"),
                        T("rank.global.msg", "Online rankings are not activated in this build. No other players are shown and nothing is invented. Your victories keep counting in Personal Records."), false, false, false);
                    return;
                case LeaderboardPageStatus.Unsupported:
                    _view.SetConnection(T("rank.status.notconnected", "GLOBAL NETWORK NOT CONNECTED"), DisconnectedColor);
                    _view.SetGlobalState(T("rank.friends.title", "FRIENDS RANKING UNAVAILABLE"), page.Message, false, false, false);
                    return;
                case LeaderboardPageStatus.Empty:
                    _view.SetConnection(OnlineHeader(), OnlineColor);
                    _view.SetSync(F("rank.sync.live", "LIVE  -  SYNCED {0}", Clock(page.FetchedUtc)), OnlineColor);
                    _view.SetGlobalState(T("rank.global.empty", "NO RANKINGS YET"),
                        T("rank.global.emptymsg3", "No commander has a verified score on this board yet. You: UNRANKED.\nWin any level while online to post your first verified score - every victory also counts in Personal Records."),
                        false, false, false);
                    _view.SetNetworkStyle(false, EmptyColor);
                    _player = page.PlayerEntry;
                    RememberOnlineMe(page);
                    BindSticky();
                    _view.SetStickyVisible(true);
                    return;
                case LeaderboardPageStatus.NotSignedIn:
                    if (_auth != null && (_auth.IsBusy || _auth.State == AlienDefense.Online.Authentication.PlayerAuthState.Initializing
                        || _auth.State == AlienDefense.Online.Authentication.PlayerAuthState.SigningIn))
                    {
                        ShowGlobalWaiting(); // StateChanged reloads the board once signed in
                        return;
                    }

                    _view.SetConnection(T("rank.status.offlinerecords", "OFFLINE RECORDS"), OfflineColor);
                    _view.SetSync(null, OfflineColor);
                    _view.SetGlobalState(T("rank.global.offline", "OFFLINE RECORDS"),
                        T("rank.global.offlinemsg", "You are offline, so live rankings cannot load. Your Personal Records keep working and nothing is lost."), false, true, false);
                    return;
                case LeaderboardPageStatus.BoardNotFound:
                    _view.SetConnection(T("rank.status.error", "CONNECTION LOST"), DisconnectedColor);
                    _view.SetGlobalState(T("rank.global.notfound", "RANKINGS UNAVAILABLE"),
                        T("rank.global.notfoundmsg", "The galactic board is not set up in this server environment yet."), false, true, false);
                    return;
                case LeaderboardPageStatus.RateLimited:
                    _view.SetConnection(T("rank.status.busy", "NETWORK BUSY"), OfflineColor);
                    _view.SetGlobalState(T("rank.global.busy", "TOO MANY REQUESTS"), T("rank.global.busymsg", "The galactic network is busy. Please try again in a moment."), false, true, false);
                    return;
                case LeaderboardPageStatus.Unauthorized:
                    _view.SetConnection(T("rank.status.error", "CONNECTION LOST"), DisconnectedColor);
                    _view.SetGlobalState(T("rank.global.unauth", "SESSION NOT ACCEPTED"),
                        T("rank.global.unauthmsg", "The server did not accept this session. It renews automatically - try again shortly."), false, true, false);
                    return;
                default: // NetworkError, Timeout, ServiceError
                    _view.SetConnection(T("rank.status.error", "CONNECTION LOST"), DisconnectedColor);
                    _view.SetGlobalState(status == LeaderboardPageStatus.Timeout ? T("rank.global.timeout", "SERVER DID NOT ANSWER") : T("rank.global.error", "NETWORK ERROR"),
                        T("rank.global.retry", "Check your connection and try again."), false, true, false);
                    return;
            }
        }

        /// <summary>Real entries (fresh, cached-offline or cached-while-syncing). Cached data is always labelled with
        /// its sync time and never as live.</summary>
        private void ShowGlobalBoard(LeaderboardPage page, bool syncingPreview, bool notLive = false, LeaderboardPageStatus reason = LeaderboardPageStatus.NotSignedIn)
        {
            bool append = page.Query.Offset > 0;
            _view.SetGlobalState(null, null, false, false, true);
            if (!append)
            {
                _top.Clear();
                _around.Clear();
                _around.AddRange(page.AroundPlayer);
                _player = page.PlayerEntry;
                _globalLimit = page.DisplayLimit > 0 ? page.DisplayLimit : int.MaxValue;
            }

            _top.AddRange(page.Entries);
            _globalTotal = Mathf.Min(Mathf.Max(page.TotalCount, _top.Count), _globalLimit);
            _global.Clear();
            _global.AddRange(_top);
            for (int i = 0; i < _around.Count; i++)
            {
                if (_around[i].Rank > _top.Count) _global.Add(_around[i]);
            }

            string when = Clock(page.FetchedUtc);
            if (syncingPreview)
            {
                _view.SetConnection(T("rank.status.syncing", "SYNCING GALACTIC DATA"), SyncingColor);
                _view.SetSync(F("rank.sync.preview", "SYNCING...  SHOWING LAST SYNC {0}", when), SyncingColor);
            }
            else if (notLive || page.IsCached)
            {
                bool offline = (page.IsCached ? page.CachedReason : reason) == LeaderboardPageStatus.NotSignedIn;
                _view.SetConnection(offline ? T("rank.status.offlinerecords", "OFFLINE RECORDS") : T("rank.status.error", "CONNECTION LOST"), OfflineColor);
                _view.SetSync(F("rank.sync.cached", "NOT LIVE  -  LAST SYNC {0}", when), OfflineColor);
            }
            else
            {
                _view.SetConnection(OnlineHeader(), OnlineColor);
                string sync = F("rank.sync.live2", "LIVE  -  SYNCED {0}  -  TOP {1}", when, _globalLimit == int.MaxValue ? _globalTotal : _globalLimit);
                string status = SyncStatusText(out Color statusColor);
                if (status != null) sync += "  -  " + status;
                _view.SetSync(sync, status != null ? statusColor : OnlineColor);
                if (!append)
                {
                    _view.FlashSync();
                    RememberOnlineMe(page);
                }
            }

            if (!append && _view.GlobalPodium != null)
            {
                for (int place = 0; place < 3; place++)
                {
                    // Unranked entries (an ally with no score yet) never stand on the podium.
                    if (place < _top.Count && _top[place].Rank > 0)
                    {
                        AlienDefense.Online.Social.PublicProfile ally = _category == LeaderboardCategory.Friends ? AllyCard(_top[place]) : null;
                        _view.GlobalPodium.SetSlot(place, ally != null ? Avatar(ally.AvatarId) : EntryAvatar(_top[place]), PodiumName(_top[place]), _top[place].Score.ToString("N0"), _top[place].IsCurrentPlayer ? T("rank.you.tag", "YOU") : string.Empty);
                    }
                    else _view.GlobalPodium.SetEmpty(place);
                }

                _view.GlobalPodium.SetCrownVisible(_top.Count > 0);
                if (!_podiumShown) _view.GlobalPodium.PlayPop();
                _podiumShown = true;
            }

            _view.GlobalList?.SetData(_global.Count, BindGlobalRow, !append);
            if (!append) _view.RevealList();
            BindSticky();
        }

        /// <summary>The name other Commanders see (Unity Player Name) - a private Google name is never shown here as if public.</summary>
        private string PublicName => _names is AlienDefense.Online.Identity.PlayerDisplayNameService s ? s.PublicCommanderName : _names?.CommanderName;

        private void BindSticky()
        {
            // The same commander name as Account Center / Profile (Unity Player Names), not a second alias.
            string me = _names != null ? PublicName
                : _auth != null && !string.IsNullOrEmpty(_auth.PlayerId) ? AlienDefense.Online.Leaderboards.CommanderAlias.For(_auth.PlayerId)
                : (_profile != null ? _profile.DisplayName : "Commander");
            Sprite avatar = Avatar(_profile != null ? _profile.AvatarId : 0);
            string status = _service.PendingSubmissionCount > 0 || _service.FirstBlockedReason != null ? SyncStatusText(out _) : null;
            if (status != null)
            {
                // Victories recorded here but not yet confirmed by the server: say so (rank shown is the server's).
                _view.SetSticky(_player != null && _player.Rank > 0 ? "#" + _player.Rank.ToString("N0") : "-", avatar, me,
                    status, _player != null && _player.Rank > 0 ? _player.Score.ToString("N0") : "-", StickyPlace(_player));
                return;
            }

            if (_category == LeaderboardCategory.Friends)
            {
                bool placed = _player != null && _player.Rank > 0;
                _view.SetSticky(placed ? "#" + _player.Rank.ToString("N0") : T("rank.unranked.short", "-"), avatar, me,
                    placed ? T("alliance.sticky.you", "Your place in the alliance")
                    : _friendsSeason ? T("alliance.sticky.noseason", "No season points yet - win a level this season")
                    : T("alliance.sticky.none", "No verified score yet - win a level online"),
                    placed ? _player.Score.ToString("N0") : "-", StickyPlace(_player));
                return;
            }

            if (_category == LeaderboardCategory.Seasonal && _season.HasValue)
            {
                bool ranked = _player != null && _player.Rank > 0;
                _view.SetSticky(ranked ? "#" + _player.Rank.ToString("N0") : T("rank.unranked.short", "-"), avatar, me, SeasonStandingText(_player),
                    ranked ? _player.Score.ToString("N0") : _season.Value.Score.ToString("N0"), StickyPlace(_player));
                return;
            }

            if (_player != null && _player.Rank > 0)
            {
                string detail = _player.AchievedUtcTicks > 0
                    ? F("rank.sticky.updated", "You  -  updated {0}", new DateTime(_player.AchievedUtcTicks, DateTimeKind.Utc).ToLocalTime().ToString("dd MMM yyyy"))
                    : T("rank.sticky.you", "You");
                _view.SetSticky("#" + _player.Rank.ToString("N0"), avatar, me, detail, _player.Score.ToString("N0"), StickyPlace(_player));
            }
            else
            {
                _view.SetSticky(T("rank.unranked.short", "-"), avatar, me, T("rank.sticky.unranked", "UNRANKED  -  no verified online score yet"), "-");
            }
        }

        /// <summary>The player's real place on the shown board for the sticky medal (0 = unranked / unknown).</summary>
        private static int StickyPlace(LeaderboardEntry player) => player != null && player.Rank > 0 ? player.Rank : 0;

        private string OnlineHeader()
        {
            if (_category == LeaderboardCategory.Friends)
            {
                int allies = _friendsService != null ? _friendsService.Friends.Count : 0;
                string head = allies == 0 ? T("alliance.status.empty", "GALACTIC ALLIANCE  -  NO ALLIES YET")
                    : allies == 1 ? T("alliance.status.one", "GALACTIC ALLIANCE  -  1 ALLY")
                    : F("alliance.status.live", "GALACTIC ALLIANCE  -  {0} ALLIES", allies);
                return _friendsSeason ? head + T("alliance.status.seasonsuffix", "  -  SEASON") : head;
            }

            if (_category != LeaderboardCategory.Seasonal || !_season.HasValue) return T("rank.status.online", "ONLINE  -  GLOBAL RANKINGS");
            TimeSpan left = _season.Value.EndUtc - DateTime.UtcNow;
            if (left < TimeSpan.Zero) left = TimeSpan.Zero;
            return F("season.status.live", "SEASON {0}  -  ENDS IN {1}d {2}h", _season.Value.SeasonId, (int)left.TotalDays, left.Hours);
        }

        /// <summary>"Gold Commander  -  4,250 pts  -  1,750 to Platinum" (+ position title in the Top 100).</summary>
        private string SeasonStandingText(LeaderboardEntry me)
        {
            int score = me != null && me.Rank > 0 ? me.Score : (_season.HasValue ? _season.Value.Score : 0);
            SeasonRankTier tier = _service.TierForSeasonScore(score);
            SeasonRankTier position = SeasonRules.PositionTitle(me != null ? me.Rank : 0);
            string text = T("season.tier." + (int)tier, SeasonRules.DisplayName(tier)) + "  -  " + F("season.points", "{0:N0} pts", score);
            int toNext = SeasonRules.PointsToNextTier(score, _service.Config != null ? _service.Config.SeasonTierThresholds : null);
            if (toNext > 0 && tier < SeasonRankTier.Diamond)
                text += "  -  " + F("season.tonext", "{0:N0} to {1}", toNext, T("season.tier." + ((int)tier + 1), SeasonRules.DisplayName(tier + 1)));
            if (position != SeasonRankTier.Unranked) text = T("season.tier." + (int)position, SeasonRules.DisplayName(position)) + "  -  " + text;
            return text;
        }

        private void BindGlobalRow(LeaderboardRowView row, int index)
        {
            if (index < 0 || index >= _global.Count) return;
            LeaderboardEntry e = _global[index];
            string detail = e.AchievedUtcTicks > 0
                ? F("rank.global.updated", "Updated {0}", new DateTime(e.AchievedUtcTicks, DateTimeKind.Utc).ToLocalTime().ToString("dd MMM yyyy"))
                : string.Empty;
            if (index > 0 && index == _top.Count) detail = T("rank.global.around", "Around your rank") + (detail.Length > 0 ? "  -  " + detail : string.Empty);
            if (_category == LeaderboardCategory.Friends && e.Rank <= 0) detail = T("alliance.row.noscore", "Ally  -  no score yet");
            // Friends: the ally's CURRENT public card (avatar + frame, as in the Friends Center) when the board entry has none
            AlienDefense.Online.Social.PublicProfile ally = _category == LeaderboardCategory.Friends ? AllyCard(e) : null;
            row.Bind(index, e, ally != null ? Avatar(ally.AvatarId) : EntryAvatar(e), RowName(e), detail, null, true);
            row.SetExtra(null, false);
            row.SetFrame(ally != null && _rankArt != null ? _rankArt.Frame(ally.Frame) : null);
        }

        // Own row: the live commander name (a rename shows at once, even before the board's cached name updates).
        /// <summary>Podium name on its own line; "YOU" goes to the separate detail line under it.</summary>
        private string PodiumName(LeaderboardEntry e) => e.IsCurrentPlayer && _names != null && e.Kind == LeaderboardEntryKind.Player ? PublicName : e.DisplayName;

        private string RowName(LeaderboardEntry e) => e.IsCurrentPlayer
            ? (_names != null && e.Kind == LeaderboardEntryKind.Player ? PublicName : e.DisplayName) + "  " + T("rank.you", "(YOU)")
            : e.DisplayName;

        private static string Clock(DateTime utc) => utc == default ? "-" : utc.ToLocalTime().ToString("HH:mm");

        private void HandleNearEnd()
        {
            if (_loadingMore || _top.Count == 0 || _top.Count >= _globalTotal || !IsAvailable || (_category != LeaderboardCategory.Global && _category != LeaderboardCategory.Seasonal)) return;
            _loadingMore = true;
            _service.Request(GlobalQuery(_top.Count), false, HandleGlobalPage);
        }

        // ------------------------------------------------------------------ profile, nickname, privacy

        private void ShowProfile(LeaderboardEntry entry)
        {
            if (_view.ProfilePopup == null || _service == null) return;
            PlayerPublicProfile p = _service.GetCurrentPlayerProfile();
            string rank = ProfileRankText(entry);
            _view.ProfilePopup.Show(p, Avatar(p.AvatarId), rank, n => F("rank.levelname", "Level {0} - {1}", n, LevelName(n)));
            _view.ProfilePopup.SetAvatar(Avatar(p.AvatarId), EquippedFrame());
            _view.ProfilePopup.SetSource(p.IsOffline ? T("rank.profile.source", "PERSONAL RECORDS - OFFLINE") : T("rank.profile.sourceon", "GLOBAL PROFILE"));
            _view.ProfilePopup.SetStat(0, T("rank.stat.score", "Campaign Score"), p.CampaignScore.ToString("N0"));
            _view.ProfilePopup.SetStat(1, T("rank.stat.level", "Campaign Progress"), p.HighestLevelCleared > 0 ? F("rank.stat.levelval", "Level {0}", p.HighestLevelCleared) : "-");
            _view.ProfilePopup.SetStat(2, T("rank.stat.wins", "Victories"), p.TotalWins.ToString());
            _view.ProfilePopup.SetStat(3, T("rank.stat.perfect", "Perfect Clears"), p.PerfectClears.ToString());
            _view.ProfilePopup.SetStat(4, T("rank.stat.honors", "Honors"), p.AchievementsUnlocked.ToString());
            SeasonStat(out string seasonValue, out Sprite seasonBadge);
            _view.ProfilePopup.SetSeasonStat(T("rank.stat.season", "Season Rank"), seasonValue, seasonBadge);
            FillHonors();
            FillProfileRecords(p);
            if (_names != null) _view.ProfilePopup.SetName(PublicName);
            _view.ProfilePopup.SetNameHint(NameRuleHint(), AlienDefense.UI.Leaderboard.LeaderboardProfilePopupView.HintState.Neutral);
            RefreshVisibility(null);
        }

        private string NameRuleHint() => _names != null
            ? T("rank.name.hint.online", "3-16 characters: letters, numbers and _ (no spaces). Others see it on the Galactic board.")
            : T("rank.name.hint", "3-18 characters: letters, numbers, _ and single spaces");

        /// <summary>The player's GLOBAL rank, from the board the profile was opened on, else the last real online answer
        /// (the same source as the commander card). Never a guessed number: unknown says so.</summary>
        private string ProfileRankText(LeaderboardEntry entry)
        {
            if (_service.IsOnlineReadAvailable && !_onlineMeKnown && _service.TryGetCachedOnlinePage(GlobalQuery(0), out LeaderboardPage cachedOnline)) RememberOnlineMe(cachedOnline);
            int rank = ResolveProfileRank(_service.IsOnlineReadAvailable, _category == LeaderboardCategory.Global ? entry : null, _onlineMeKnown, _onlineMe);
            return rank > 0 ? F("rank.profile.rank", "Global rank #{0}", rank)
                : rank == ProfileRankUnranked ? T("rank.profile.unranked", "Global rank: UNRANKED")
                : rank == ProfileRankNotLoaded ? T("rank.profile.notloaded", "Global rank: not loaded yet (open GLOBAL)")
                : T("rank.profile.offline", "Global rank: not connected");
        }

        public const int ProfileRankUnranked = 0, ProfileRankNotLoaded = -1, ProfileRankNotConnected = -2;

        /// <summary>Pure rule for the profile rank: the Global board entry the profile was opened from, else the player's
        /// last real online entry (the commander card source). Never the Personal (device) list - that list has no global rank.</summary>
        public static int ResolveProfileRank(bool onlineRead, LeaderboardEntry openedFromGlobal, bool onlineKnown, LeaderboardEntry onlineMe)
        {
            if (!onlineRead) return ProfileRankNotConnected;
            if (openedFromGlobal != null && openedFromGlobal.IsCurrentPlayer && openedFromGlobal.Kind == LeaderboardEntryKind.Player && openedFromGlobal.Rank > 0) return openedFromGlobal.Rank;
            if (!onlineKnown) return ProfileRankNotLoaded;
            return onlineMe != null && onlineMe.Rank > 0 ? onlineMe.Rank : ProfileRankUnranked;
        }

        /// <summary>The real equipped cosmetic frame when the cosmetics service has loaded it (read only), else null.</summary>
        private Sprite EquippedFrame()
        {
            AlienDefense.Online.Social.CosmeticsService c = _socialRanks != null ? _socialRanks.Cosmetics : null;
            return c != null && c.IsLoaded && _rankArt != null ? _rankArt.Frame(c.EquippedFrame) : null;
        }

        /// <summary>Season Rank card: the held tier and its official badge while a server season exists; otherwise
        /// "Not started" with the neutral season icon (never a fake Bronze).</summary>
        private void SeasonStat(out string value, out Sprite badge)
        {
            badge = null;
            if (!_season.HasValue)
            {
                value = T("rank.stat.noseason", "Not started");
                return;
            }

            SeasonRankTier tier = StandingFor(_category == LeaderboardCategory.Seasonal ? _player : null).Display;
            value = tier == SeasonRankTier.Unranked ? T("rank.stat.seasonunranked", "Unranked") : TierName(tier);
            if (tier != SeasonRankTier.Unranked && _view.SeasonGallery != null) badge = _view.SeasonGallery.IconFor(tier);
        }

        private void FillProfileRecords(PlayerPublicProfile p)
        {
            int n = _view.ProfilePopup.RecordRowCount;
            for (int i = 0; i < n; i++)
            {
                if (p == null || i >= p.BestRecords.Count)
                {
                    _view.ProfilePopup.SetRecord(i, null, null, null, null, false);
                    continue;
                }

                LeaderboardEntry e = p.BestRecords[i];
                string wins = e.Wins == 1 ? T("rank.row.win", "1 win") : F("rank.row.wins", "{0} wins", e.Wins);
                string detail = (e.HpPercent >= 100 ? T("rank.row.perfectclear", "Perfect Clear") : F("rank.row.hpbest", "{0}% HP best", e.HpPercent)) + "  -  " + wins;
                _view.ProfilePopup.SetRecord(i, Thumbnail(e.LevelId), F("rank.levelname", "Level {0} - {1}", e.LevelNumber, LevelName(e.LevelNumber)), detail, e.Score.ToString("N0"), e.HpPercent >= 100);
            }
        }

        /// <summary>Display-only check while typing (the same policy the save uses); nothing is saved here.</summary>
        private void HandleNameEdited(string raw)
        {
            if (_names == null || _view == null || _view.ProfilePopup == null) return;
            AlienDefense.Online.Identity.CommanderNameIssue issue = _names.Validate(raw, out string normalized);
            if (issue != AlienDefense.Online.Identity.CommanderNameIssue.None)
                _view.ProfilePopup.SetNameHint(AlienDefense.Online.Identity.CommanderNamePolicy.Describe(issue), AlienDefense.UI.Leaderboard.LeaderboardProfilePopupView.HintState.Error);
            else if (string.Equals(normalized, PublicName, StringComparison.Ordinal))
                _view.ProfilePopup.SetNameHint(T("rank.name.same", "This is your current commander name."), AlienDefense.UI.Leaderboard.LeaderboardProfilePopupView.HintState.Neutral);
            else
                _view.ProfilePopup.SetNameHint(T("rank.name.valid", "Valid name - tap SAVE to use it."), AlienDefense.UI.Leaderboard.LeaderboardProfilePopupView.HintState.Valid);
        }

        private void FillHonors()
        {
            int slot = 0, unlockedTiers = 0, totalTiers = 0;
            if (_missions != null && _missions.IsAvailable)
            {
                _missions.GetAchievementGroups(_groups);
                _missions.GetHonorsProgress(out unlockedTiers, out totalTiers);
                for (int g = 0; g < _groups.Count && slot < _view.ProfilePopup.HonorSlots; g++)
                {
                    _missions.GetGroupTiers(_groups[g], _tiers);
                    if (_tiers.Count == 0) continue;
                    // Same rule and art as the Galactic Missions honors grid: shown only once a tier is unlocked (ready or
                    // claimed), with the badge of the HIGHEST unlocked tier. Locked / secret honors are never shown here.
                    AlienDefense.UI.Missions.MissionsPresenter.GroupSummary(_tiers, out int unlocked, out _, out _, out MissionTier highest);
                    if (unlocked == 0) continue;
                    Sprite badge = _honorArt != null ? _honorArt.ResolveBadge(_groups[g], highest, false) : null;
                    _view.ProfilePopup.SetHonor(slot++, badge != null ? badge : Emblem(_groups[g]));
                }
            }

            for (int s = slot; s < _view.ProfilePopup.HonorSlots; s++) _view.ProfilePopup.SetHonor(s, null);
            _view.ProfilePopup.SetHonorsSummary(totalTiers > 0 ? F("rank.honors.count", "{0}/{1} tiers unlocked", unlockedTiers, totalTiers) : string.Empty,
                slot == 0 ? T("rank.honors.none", "No honors yet - complete Galactic Missions to earn them.") : null);
        }

        private async void HandleNameSubmitted(string raw)
        {
            if (_profile == null) return;
            if (_names != null)
            {
                _view.ProfilePopup.SetNameHint(T("rank.name.saving", "Updating your commander name..."), AlienDefense.UI.Leaderboard.LeaderboardProfilePopupView.HintState.Busy);
                AlienDefense.Online.Identity.NameChangeResult result = await _names.RenameAsync(raw);
                if (_destroyed || _view == null || _view.ProfilePopup == null) return;
                _view.ProfilePopup.SetName(PublicName);
                _view.ProfilePopup.SetNameHint(result.Message, result.Status == AlienDefense.Online.Identity.NameChangeStatus.Changed
                    ? AlienDefense.UI.Leaderboard.LeaderboardProfilePopupView.HintState.Valid
                    : result.Succeeded ? AlienDefense.UI.Leaderboard.LeaderboardProfilePopupView.HintState.Neutral : AlienDefense.UI.Leaderboard.LeaderboardProfilePopupView.HintState.Error);
                if (result.Status == AlienDefense.Online.Identity.NameChangeStatus.Changed)
                {
                    BindSticky();
                    if (_category == LeaderboardCategory.Global) Load(true); // the board shows the new name on the next read
                    else if (_category == LeaderboardCategory.Campaign) LoadPersonal();
                }

                return;
            }

            if (_profile.TrySetDisplayName(raw, out string error))
            {
                _view.ProfilePopup.SetName(_profile.DisplayName);
                _view.ProfilePopup.SetNameHint(_service.IsOnline ? T("rank.name.saved.online", "Nickname saved. The server checks it before it appears publicly.")
                    : T("rank.name.saved", "Nickname saved on this device."), false);
                if (_category == LeaderboardCategory.Campaign) LoadPersonal();
            }
            else
            {
                _view.ProfilePopup.SetNameHint(string.IsNullOrEmpty(error) ? T("rank.name.invalid", "That nickname is not allowed.") : error, true);
            }
        }

        private void HandleVisibility(bool isPublic)
        {
            VisibilityChangeResult result = _service.SetPublicVisibility(isPublic, r => RefreshVisibility(r));
            RefreshVisibility(result);
            if (_category == LeaderboardCategory.Campaign) LoadPersonal();
        }

        private void RefreshVisibility(VisibilityChangeResult? last)
        {
            bool isPublic = _service.IsPublic;
            string status;
            var sync = AlienDefense.UI.Leaderboard.LeaderboardProfilePopupView.SyncState.Info;
            if (last == VisibilityChangeResult.Synced)
            {
                status = T("rank.privacy.synced", "Updated on the leaderboard server.");
                sync = AlienDefense.UI.Leaderboard.LeaderboardProfilePopupView.SyncState.Synced;
            }
            else if (_service.VisibilitySyncPending && !_service.IsOnline)
            {
                status = T("rank.privacy.pending", "Saved on this device - NOT synced yet (online rankings are not connected).");
                sync = AlienDefense.UI.Leaderboard.LeaderboardProfilePopupView.SyncState.Pending;
            }
            else if (_service.VisibilitySyncPending)
            {
                // online, but the server has not confirmed it yet (request running, or it failed and will be sent again)
                status = T("rank.privacy.pendingonline", "Saved on this device - waiting for the leaderboard server to confirm.");
                sync = AlienDefense.UI.Leaderboard.LeaderboardProfilePopupView.SyncState.Pending;
            }
            else status = T("rank.privacy.saved", "Saved on this device.");
            string explain = isPublic
                ? T("rank.privacy.publicexplain", "PUBLIC: when online rankings launch, your nickname, avatar and campaign score can appear in public rankings and you can earn season rank rewards.")
                : T("rank.privacy.privateexplain", "PRIVATE: you will not appear in public rankings (and cannot earn public rank rewards). Personal Records keep working.");
            _view.ProfilePopup.SetVisibility(isPublic, status, explain, sync);
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>HOW RANKING WORKS as cards, from the real config and formula (the same values the score code uses).</summary>
        private void BindHelp()
        {
            _view.SetHelpText(BuildHelpText()); // legacy single-text layout (ignored when the sectioned view is used)
            RankingsHelpView h = _view.Help;
            if (h == null) return;
            LeaderboardConfig c = _service != null ? _service.Config : null;
            var points = new List<int>(8);
            if (c != null) for (int i = 0; i < c.Levels.Count; i++) points.Add(c.Levels[i].BasePoints);
            h.SetLevelPoints(T("rank.help.s.points", "LEVEL POINTS"), points);

            string run = c == null ? null : c.FormulaVersion == 2
                ? T("rank.help.s.run2", "Level points\n+ base HP bonus: level points x HP% / 200 (up to +50%)\n+ Perfect Clear bonus: a quarter of the level points (base untouched)\nWhole numbers, rounded down.")
                : F("rank.help.s.run1", "Level points\n+ {0} per % of base HP left\n+ {1} for a Perfect Clear (base untouched)", c.PointsPerHpPercent, c.PerfectClearBonus);
            h.SetSection(0, c != null ? T("rank.help.s.runtitle", "RUN SCORE") : null, run);
            if (c != null && c.Levels.Count >= 3)
                h.SetExample(F("rank.help.s.example", "Example: Level 3 won with 82% base HP"), LeaderboardScoring.RunScore(c, c.Levels[2].LevelId, 82).ToString("N0"));
            else h.SetExample(null, null);

            h.SetSection(1, T("rank.help.s.campaigntitle", "CAMPAIGN SCORE"),
                T("rank.help.s.campaign", "The sum of your BEST run on each level. Replaying a level only changes it when you beat that level's best."));
            h.SetSection(2, T("rank.help.s.tiestitle", "TIES"),
                T("rank.help.s.ties", "Equal scores: the higher level cleared wins, then more Perfect Clears, then whoever reached the score first."));
            bool online = _service != null && _service.IsOnlineReadAvailable;
            int top = c != null ? c.OnlineTopLimit : 100;
            h.SetSection(3, T("rank.help.s.globaltitle", "GLOBAL RANKINGS"), online
                ? F("rank.help.s.global", "GLOBAL shows the live galactic board: the Top {0} commanders and your own rank (or UNRANKED until you have a verified score).", top)
                : T("rank.help.s.globaloff", "Online rankings are not connected in this build, so you see your own victories (Personal Records)."));
            string server = T("rank.help.s.server", "The galactic server recalculates every submitted score from the level and the base HP of the run. The score shown on this device is a prediction until the server confirms it.");
            if (_service != null && !_service.IsOnline)
                server += "\n" + T("rank.help.upload", "<b>Score upload</b> opens once secure server validation is live. Until then nothing is sent - your victories are kept in Personal Records.");
            if (c != null && !c.FormulaApproved && ShowProposedTags) server += "\n<color=#FFD45B>" + T("rank.help.proposed", "Score formula: PROPOSED - pending approval.") + "</color>";
            h.SetSection(4, T("rank.help.s.servertitle", "SERVER SCORE CHECK"), server);
            h.SetSection(5, T("rank.help.s.privacytitle", "PUBLIC NAME & PRIVACY"),
                T("rank.help.s.privacy", "Boards show your public commander name (Commander-XXXX until you choose one in Commander Profile), your avatar and your score - never an email or account id.\nPUBLIC / PRIVATE in Commander Profile decides whether you appear on public boards."));
        }

        private string BuildHelpText()
        {
            LeaderboardConfig c = _service != null ? _service.Config : null;
            var sb = new System.Text.StringBuilder(600);
            sb.Append("<b>").Append(T("rank.help.title", "HOW RANKING WORKS")).Append("</b>\n\n");
            if (c != null)
            {
                sb.Append(T("rank.help.levelpoints", "Level points:")).Append(' ');
                for (int i = 0; i < c.Levels.Count; i++)
                {
                    if (i > 0) sb.Append("  ");
                    sb.Append("L").Append(i + 1).Append(' ').Append(c.Levels[i].BasePoints);
                }

                sb.Append("\n\n").Append(c.FormulaVersion == 2
                    ? T("rank.help.run2", "<b>Run score</b> = level points + level points x HP% / 200 (up to +50%) + a quarter of the level points for a Perfect Clear (base untouched). Whole numbers, rounded down.")
                    : F("rank.help.run", "<b>Run score</b> = level points + {0} per % base HP left + {1} for a Perfect Clear (base untouched).", c.PointsPerHpPercent, c.PerfectClearBonus));
                sb.Append("\n").Append(F("rank.help.example2", "Example: Level 3 won with 82% HP = {0:N0}.", LeaderboardScoring.RunScore(c, "level_03", 82)));
                sb.Append("\n").Append(T("rank.help.server", "The galactic server recalculates every score - the number shown on this device is a prediction."));
            }

            sb.Append("\n\n").Append(T("rank.help.campaign", "<b>Campaign score</b> = the sum of your BEST run on each level. Replaying an easy level can never raise it above that level's best."));
            sb.Append("\n\n").Append(T("rank.help.ties", "<b>Ties</b>: higher level cleared, then more Perfect Clears, then whoever reached it first."));
            sb.Append("\n\n").Append(_service != null && _service.IsOnlineReadAvailable
                ? T("rank.help.online2", "<b>GLOBAL</b> shows the live Unity Cloud board (Top 100, your rank or UNRANKED). Commanders appear under their public commander name (Commander-XXXX until renamed) - never an email or account id.")
                : T("rank.help.offline", "<b>This build</b>: online rankings are not connected, so you see your own verified victories (Personal Records)."));
            if (_service != null && !_service.IsOnline)
            {
                sb.Append("\n\n").Append(T("rank.help.upload", "<b>Score upload</b> opens once secure server validation is live. Until then nothing is sent - your victories are kept in Personal Records."));
            }
            if (c != null && !c.FormulaApproved && ShowProposedTags) sb.Append("\n\n<color=#FFD45B>").Append(T("rank.help.proposed", "Score formula: PROPOSED - pending approval.")).Append("</color>");
            return sb.ToString();
        }

        private string LevelName(int number)
        {
            int i = number - 1;
            string fallback = i >= 0 && i < _levelNames.Length && !string.IsNullOrEmpty(_levelNames[i]) ? _levelNames[i] : "Level " + number;
            return T("chapter." + number + ".title", fallback);
        }

        private Sprite Thumbnail(string levelId)
        {
            return _levels != null && _levels.TryResolve(levelId, out LevelCatalogEntry e) && e != null ? e.MenuPreviewSprite : null;
        }

        /// <summary>Portrait for an avatar index: the cosmetic avatar library (same art as Profile / Social), else the legacy list.</summary>
        private Sprite Avatar(int id)
        {
            if (_rankArt != null && _rankArt.HasAvatars)
            {
                Sprite cosmetic = _rankArt.Avatar(Mathf.Max(0, id));
                if (cosmetic != null) return cosmetic;
            }

            if (_avatars == null || _avatars.Length == 0) return null;
            return _avatars[Mathf.Clamp(id, 0, _avatars.Length - 1)];
        }

        /// <summary>Row / podium portrait. The current player always shows the avatar equipped on this device (the same as
        /// Profile and the sticky card): the server copy of the avatar id only refreshes with the next score submission, so it
        /// can be older. Other players show their public server avatar. Presentation only - no cloud profile write.</summary>
        [Tooltip("QA only: show 'PROPOSED' notes (season ranks, score formula) in development / Editor builds. Never in a release build.")]
        [SerializeField] private bool _showProposedTagsInDevBuilds;

        public bool ShowProposedTags => _showProposedTagsInDevBuilds && Debug.isDebugBuild;

        private Sprite EntryAvatar(LeaderboardEntry e) => e != null && e.IsCurrentPlayer && _profile != null ? Avatar(_profile.AvatarId) : Avatar(e != null ? e.AvatarId : 0);

        private Sprite Emblem(string group)
        {
            for (int i = 0; i < _emblemGroups.Length && i < _emblems.Length; i++)
            {
                if (_emblemGroups[i] == group) return _emblems[i];
            }

            return null;
        }
    }
}
