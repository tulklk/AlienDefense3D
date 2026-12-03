using System;
using System.Collections.Generic;
using AlienDefense.Leaderboards;
using AlienDefense.Online.Social;
using UnityEngine;

namespace AlienDefense.UI.Leaderboard
{
    /// <summary>Social Phase 3 rankings inside GALACTIC RANKINGS: on the Global and Friends tabs a category selector
    /// (CAMPAIGN / POWER / ZOMBIES) and a period selector (WEEK / MONTH / ALL-TIME). CAMPAIGN keeps the existing verified
    /// pipeline untouched; POWER and ZOMBIES read galactic_social "ranking" (server-side boards, server-side submission).
    /// The same podium, recycled rows, sticky bar and profile opening are reused; rows also show title and avatar frame.</summary>
    public sealed partial class LeaderboardPresenter
    {
        private static readonly RankCategory[] SelectorCategories = { RankCategory.CampaignProgress, RankCategory.CombatPower, RankCategory.ZombieSlayer };
        private static readonly RankPeriod[] SelectorPeriods = { RankPeriod.Weekly, RankPeriod.Monthly, RankPeriod.AllTime };

        private SocialService _socialRanks;
        private AlienDefense.UI.Social.CosmeticArtLibrary _rankArt;
        private RankCategory _rankCategory = RankCategory.CampaignProgress;
        private RankPeriod _rankPeriod = RankPeriod.AllTime;
        private readonly List<RankEntry> _rankRows = new List<RankEntry>(64);
        private RankPage _rankPage;
        private int _rankGeneration;
        private bool _rankLoading;

        /// <summary>Called by MainMenuPresenter where Social is built (development today); nothing changes elsewhere.</summary>
        public void AttachSocialRankings(SocialService social, AlienDefense.UI.Social.CosmeticArtLibrary art)
        {
            if (_view == null || social == null || !social.IsEnabled || !_view.HasRankSelector) return;
            _socialRanks = social;
            _rankArt = art;
            _view.RankCategoryClicked += HandleRankCategory;
            _view.RankPeriodClicked += HandleRankPeriod;
            _view.RankSeasonClicked += HandleRankSeason;
            _socialRanks.Sessions.SessionChanged += HandleRankSession;
            UpdateRankSelector();
        }

        private bool SocialBoardActive => _socialRanks != null && _rankCategory != RankCategory.CampaignProgress
            && (_category == LeaderboardCategory.Global || _category == LeaderboardCategory.Friends);

        private void DetachSocialRankings()
        {
            if (_socialRanks == null) return;
            _socialRanks.Sessions.SessionChanged -= HandleRankSession;
            if (_view != null)
            {
                _view.RankCategoryClicked -= HandleRankCategory;
                _view.RankPeriodClicked -= HandleRankPeriod;
                _view.RankSeasonClicked -= HandleRankSeason;
            }

            _socialRanks = null;
        }

        private void UpdateRankSelector()
        {
            if (_view == null || !_view.HasRankSelector) return;
            bool visible = _socialRanks != null && (_category == LeaderboardCategory.Global || _category == LeaderboardCategory.Friends);
            var enabled = new bool[SelectorPeriods.Length];
            for (int i = 0; i < enabled.Length; i++) enabled[i] = SocialRankingService.Supports(_rankCategory, SelectorPeriods[i]);
            // Friends + Campaign while a season is live: the season board is a 4th TIME PERIOD chip (no separate ALL-TIME button)
            bool seasonChip = visible && FriendsSeasonChipOffered;
            int period = seasonChip && _friendsSeason ? -1 : Array.IndexOf(SelectorPeriods, _rankPeriod);
            _view.SetRankSelector(visible, Array.IndexOf(SelectorCategories, _rankCategory), period, enabled, seasonChip ? (_friendsSeason ? 1 : 0) : -1);
        }

        /// <summary>The Friends campaign board can show the current season instead of all-time (only while a season is live).</summary>
        private bool FriendsSeasonChipOffered => _socialRanks != null && _category == LeaderboardCategory.Friends && _rankCategory == RankCategory.CampaignProgress && FriendsSeasonOffered;

        /// <summary>Friends tab: makes sure the allies' public cards (avatar + frame) are loaded, then redraws the rows once.</summary>
        private async void LoadAllyCards()
        {
            if (_socialRanks == null) return;
            var r = _socialRanks.Relationships;
            bool missing = false;
            foreach (AlienDefense.Online.Social.SocialPerson p in r.Friends) missing |= p.Profile == null;
            if (!missing) return;
            try
            {
                await r.LoadCardsAsync(r.Friends);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Rankings] ally cards not loaded: " + e.Message);
                return;
            }

            if (_view != null && _view.IsOpen && _category == LeaderboardCategory.Friends && !SocialBoardActive && _view.GlobalList != null)
                _view.GlobalList.SetData(_global.Count, BindGlobalRow, false);
        }

        private void HandleRankSeason()
        {
            if (!FriendsSeasonChipOffered || _friendsSeason) return;
            _friendsSeason = true;
            _podiumShown = false;
            Load(false);
        }

        /// <summary>The friend's public card (current avatar and frame) for an alliance row of the campaign board; null when unknown.</summary>
        private AlienDefense.Online.Social.PublicProfile AllyCard(LeaderboardEntry e)
        {
            if (_socialRanks == null || e == null || e.IsCurrentPlayer || string.IsNullOrEmpty(e.Handle)) return null;
            foreach (AlienDefense.Online.Social.SocialPerson p in _socialRanks.Relationships.Friends)
            {
                string handle = p.Profile != null && !string.IsNullOrEmpty(p.Profile.Handle) ? p.Profile.Handle : p.Name + "#" + p.Tag;
                if (string.Equals(handle, e.Handle, StringComparison.OrdinalIgnoreCase)) return p.Profile;
            }

            return null;
        }

        private void HandleRankCategory(int index)
        {
            if (index < 0 || index >= SelectorCategories.Length || SelectorCategories[index] == _rankCategory) return;
            _rankCategory = SelectorCategories[index];
            if (!SocialRankingService.Supports(_rankCategory, _rankPeriod)) _rankPeriod = RankPeriod.AllTime;
            _podiumShown = false;
            Load(false);
        }

        private void HandleRankPeriod(int index)
        {
            if (index < 0 || index >= SelectorPeriods.Length) return;
            if (FriendsSeasonChipOffered && _friendsSeason && SelectorPeriods[index] == RankPeriod.AllTime)
            {
                _friendsSeason = false; // back from the SEASON chip to the all-time alliance board
                _podiumShown = false;
                Load(false);
                return;
            }

            if (SelectorPeriods[index] == _rankPeriod) return;
            if (!SocialRankingService.Supports(_rankCategory, SelectorPeriods[index])) return;
            _rankPeriod = SelectorPeriods[index];
            _podiumShown = false;
            Load(false);
        }

        private void HandleRankSession(SocialSession session)
        {
            _rankRows.Clear();
            _rankPage = null;
            _rankGeneration++;
            if (_view != null && _view.IsOpen && SocialBoardActive) Load(true);
        }

        private RankScope RankScopeNow => _category == LeaderboardCategory.Friends ? RankScope.Friends : RankScope.Global;

        private async void LoadSocialBoard(bool force, int offset = 0)
        {
            if (_socialRanks == null) return;
            int generation = ++_rankGeneration;
            RankCategory category = _rankCategory;
            RankPeriod period = _rankPeriod;
            RankScope scope = RankScopeNow;
            bool append = offset > 0;
            if (!append)
            {
                RankPage cached = _socialRanks.Rankings.Cached(category, period, scope);
                if (cached != null) ShowSocialBoard(cached, true);
                else
                {
                    _view.SetConnection(T("rank.status.syncing", "SYNCING GALACTIC DATA"), SyncingColor);
                    _view.SetSync(null, SyncingColor);
                    _view.SetGlobalState(T("rank.global.connecting", "SCANNING GALACTIC NETWORK"), BoardTitle(category, period), true, false, false);
                }

                _view.SetRefreshBusy(true, T("rank.refresh", "REFRESH"), T("rank.refresh.busy", "SYNCING"));
            }

            _rankLoading = true;
            SocialResult<RankPage> r = await _socialRanks.Rankings.GetAsync(category, period, scope, offset, force);
            if (_destroyed || generation != _rankGeneration || _view == null || !_view.IsOpen || !SocialBoardActive) return;
            _rankLoading = false;
            if (!append) _view.SetRefreshBusy(false, T("rank.refresh", "REFRESH"), T("rank.refresh.busy", "SYNCING"));
            if (r.Succeeded && r.Value != null)
            {
                if (append) AppendSocialBoard(r.Value);
                else ShowSocialBoard(r.Value, false, r.IsStale);
                return;
            }

            if (append) return;
            bool offline = r.Error == SocialErrorCode.NetworkUnavailable;
            _view.SetConnection(offline ? T("rank.status.offlinerecords", "OFFLINE RECORDS") : T("rank.status.error", "CONNECTION LOST"), offline ? OfflineColor : DisconnectedColor);
            _view.SetGlobalState(offline ? T("rank.global.offline", "OFFLINE RECORDS") : T("rank.global.error", "NETWORK ERROR"),
                offline ? T("rank.social.offlinemsg", "You are offline, so this ranking cannot load.") : T("rank.global.retry", "Check your connection and try again."), false, true, false);
        }

        private void ShowSocialBoard(RankPage page, bool preview, bool stale = false)
        {
            _rankPage = page;
            _rankRows.Clear();
            _rankRows.AddRange(page.Entries);
            if (_rankRows.Count == 0)
            {
                _view.SetConnection(BoardHeader(page), OnlineColor);
                _view.SetSync(SyncLine(page, preview, stale), preview || stale ? OfflineColor : OnlineColor);
                _view.SetGlobalState(T("rank.global.empty", "NO RANKINGS YET"), page.Scope == RankScope.Friends
                        ? T("rank.social.emptyfriends", "None of your friends is on this board yet.")
                        : T("rank.social.empty", "No commander is on this board yet. Play a battle to post your first score."), false, false, false);
                _view.SetNetworkStyle(false, EmptyColor);
                BindSocialSticky();
                _view.SetStickyVisible(true);
                return;
            }

            _view.SetGlobalState(null, null, false, false, true);
            _view.SetConnection(BoardHeader(page), OnlineColor);
            _view.SetSync(SyncLine(page, preview, stale), preview || stale ? OfflineColor : OnlineColor);
            if (_view.GlobalPodium != null)
            {
                for (int place = 0; place < 3; place++)
                {
                    if (place < _rankRows.Count && _rankRows[place].Rank > 0)
                        _view.GlobalPodium.SetSlot(place, Avatar(_rankRows[place].AvatarId), SocialRowName(_rankRows[place]), _rankRows[place].Score.ToString("N0"), TitleOf(_rankRows[place]));
                    else _view.GlobalPodium.SetEmpty(place);
                }

                _view.GlobalPodium.SetCrownVisible(true);
                if (!_podiumShown) _view.GlobalPodium.PlayPop();
                _podiumShown = true;
            }

            _view.GlobalList?.SetData(_rankRows.Count, BindSocialRow, true);
            _view.RevealList();
            BindSocialSticky();
        }

        private void AppendSocialBoard(RankPage page)
        {
            _rankPage = page;
            _rankRows.AddRange(page.Entries);
            _view.GlobalList?.SetData(_rankRows.Count, BindSocialRow, false);
        }

        private void BindSocialRow(LeaderboardRowView row, int index)
        {
            if (index < 0 || index >= _rankRows.Count) return;
            RankEntry e = _rankRows[index];
            string detail = TitleOf(e);
            if (e.Level.HasValue) detail = (detail.Length > 0 ? detail + "  -  " : string.Empty) + F("rank.social.level", "Lv. {0}", e.Level.Value);
            row.Bind(index, ToEntry(e), Avatar(e.AvatarId), SocialRowName(e), detail, null, true);
            row.SetExtra(null, false);
            row.SetFrame(_rankArt != null && !e.IsHidden ? _rankArt.Frame(e.Frame) : null);
        }

        private void BindSocialSticky()
        {
            RankPage p = _rankPage;
            string me = _names != null ? PublicName : (_profile != null ? _profile.DisplayName : "Commander");
            Sprite avatar = Avatar(_profile != null ? _profile.AvatarId : 0);
            bool ranked = p != null && p.Ranked && p.MyRank > 0;
            string detail = p == null || !p.RankKnown ? T("rank.social.unknown", "Your place is not known right now")
                : ranked ? (p.Scope == RankScope.Friends ? T("alliance.sticky.you", "Your place in the alliance") : T("rank.sticky.you", "You"))
                : T("rank.social.unranked", "UNRANKED  -  play a battle while online to appear");
            _view.SetSticky(ranked ? "#" + p.MyRank.ToString("N0") : T("rank.unranked.short", "-"), avatar, me, detail, ranked ? p.MyScore.ToString("N0") : "-", ranked ? p.MyRank : 0);
        }

        /// <summary>Opening a row: the own row opens the own profile card; others by Friend Code (never a Player ID).</summary>
        private void HandleSocialEntry(int index)
        {
            if (index < 0 || index >= _rankRows.Count) return;
            RankEntry e = _rankRows[index];
            if (e.IsSelf)
            {
                PublicProfileOpener?.Invoke(_socialRanks?.Profiles.FriendCode, null);
                return;
            }

            if (!e.IsHidden && !string.IsNullOrEmpty(e.FriendCode)) PublicProfileOpener?.Invoke(e.FriendCode, e.DisplayName);
        }

        private void HandleSocialNearEnd()
        {
            if (_rankLoading || _rankPage == null || _rankPage.NextOffset <= 0 || _rankPage.Scope != RankScope.Global) return;
            LoadSocialBoard(false, _rankPage.NextOffset);
        }

        private LeaderboardEntry ToEntry(RankEntry e) => new LeaderboardEntry
        {
            Rank = e.Rank,
            Kind = LeaderboardEntryKind.Player,
            DisplayName = e.DisplayName,
            Handle = e.IsHidden ? null : e.FriendCode,
            AvatarId = e.AvatarId,
            Score = (int)Math.Min(int.MaxValue, Math.Max(0, e.Score)),
            IsCurrentPlayer = e.IsSelf
        };

        private string SocialRowName(RankEntry e) => e.IsSelf ? e.DisplayName + "  " + T("rank.you", "(YOU)")
            : e.IsHidden ? T("rank.social.hidden", "Hidden Commander") : e.DisplayName;

        private string TitleOf(RankEntry e)
        {
            CosmeticDefinition d = e.IsHidden ? null : CosmeticCatalog.Find(e.Title);
            return d != null && d.Kind == CosmeticKind.Title ? d.Name : string.Empty;
        }

        private string BoardTitle(RankCategory c, RankPeriod p)
        {
            string cat = c == RankCategory.CombatPower ? T("rank.cat.power", "COMBAT POWER") : c == RankCategory.ZombieSlayer ? T("rank.cat.zombies", "ZOMBIE SLAYER") : T("rank.cat.campaign", "CAMPAIGN");
            string per = p == RankPeriod.Weekly ? T("rank.period.weekly", "WEEKLY") : p == RankPeriod.Monthly ? T("rank.period.monthly", "MONTHLY") : T("rank.period.alltime", "ALL-TIME");
            return cat + "  -  " + per;
        }

        private string BoardHeader(RankPage page)
        {
            string head = BoardTitle(page.Category, page.Period);
            if (page.Scope == RankScope.Friends) head = T("alliance.status.short", "ALLIANCE") + "  -  " + head;
            if (!page.ResetsUtc.HasValue) return head;
            TimeSpan left = page.ResetsUtc.Value - (DateTime.UtcNow + page.ServerOffset);
            return head + "  -  " + F("rank.social.resets", "RESETS IN {0}", AlienDefense.UI.Social.SocialText.Span(left));
        }

        private string SyncLine(RankPage page, bool preview, bool stale)
        {
            string when = Clock(page.FetchedUtc);
            if (preview) return F("rank.sync.preview", "SYNCING...  SHOWING LAST SYNC {0}", when);
            if (stale) return F("rank.sync.cached", "NOT LIVE  -  LAST SYNC {0}", when);
            return F("rank.social.live", "LIVE  -  SYNCED {0}", when);
        }
    }
}
