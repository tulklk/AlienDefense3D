using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AlienDefense.Online.Identity;
using AlienDefense.Online.Social;
using UnityEngine;

namespace AlienDefense.UI.Social
{
    /// <summary>Drives the FRIENDS CENTER from the real SocialService. Every event only marks the screen dirty; it is redrawn at
    /// most once per frame by SocialMenuPresenter.Tick. Nothing is shown as done before the server confirmed it.</summary>
    public sealed class FriendsCenterPresenter
    {
        private const float CardRetrySeconds = 2f, CardRetryMax = 30f;

        private readonly FriendsCenterView _view;
        private readonly SocialService _social;
        private readonly IPlayerDisplayNameService _names;
        private readonly SocialText _text;
        private readonly SocialDialogView _dialog;
        private readonly Func<int, Sprite> _avatar;
        private readonly Action<string, bool> _toast;
        private readonly List<SocialRowModel> _rows = new List<SocialRowModel>();
        private readonly float[] _scroll = new float[7]; // per tab; 5 = sent requests, 6 = received gifts
        private readonly HashSet<string> _giftBusy = new HashSet<string>();
        private bool _giftReceive;
        private bool _giftBulkBusy;
        private float _nextSecond;
        private FriendsTab _tab = FriendsTab.Friends;
        private bool _sentPage;
        private FriendSort _sort;
        private string _filter = string.Empty;
        private bool _open;
        private bool _dirty;
        private SocialServiceState _shownState;
        private float _nextStateCheck;
        private bool _resetScroll;
        private bool _working;
        private bool _openedOnce;
        private SocialErrorCode _openError;
        private float _nextCards;
        private float _cardDelay = CardRetrySeconds;
        private bool _cardsWanted;

        public FriendsCenterPresenter(FriendsCenterView view, SocialService social, IPlayerDisplayNameService names, SocialText text, SocialDialogView dialog,
            Func<int, Sprite> avatar, Action<string, bool> toast)
        {
            _view = view;
            _social = social;
            _names = names;
            _text = text;
            _dialog = dialog;
            _avatar = avatar;
            _toast = toast;
            _view.List.Configure(avatar, text);
            _view.CloseClicked += Close;
            _view.RefreshClicked += HandleRefresh;
            _view.PrivacyClicked += HandlePrivacy;
            _view.IdentityClicked += HandleIdentity;
            _view.CopyClicked += HandleCopy;
            _view.ShareClicked += HandleShare;
            _view.TabClicked += HandleTab;
            _view.FilterChanged += HandleFilter;
            _view.SortClicked += HandleSort;
            _view.SearchChanged += HandleSearchChanged;
            _view.SearchSubmitted += HandleSearchSubmitted;
            _view.RequestPageClicked += HandleRequestPage;
            _view.StateButtonClicked += HandleStateButton;
            _view.GiftPageClicked += HandleGiftPage;
            _view.GiftBulkClicked += HandleGiftBulk;
            _view.List.RowCommanded += HandleRow;
            _view.List.NearEnd += HandleNearEnd;
            _social.Relationships.Changed += MarkDirty;
            _social.Profiles.Changed += MarkDirty;
            _social.Directory.Changed += MarkDirty;
            _social.Notifications.PendingRequestsChanged += MarkDirty;
            _social.Gifts.Changed += MarkDirty;
        }

        public event Action<string, PublicProfile> ProfileRequested;
        public event Action SelfProfileRequested;
        public event Action PrivacyRequested;

        public bool IsOpen => _open;
        public FriendsTab Tab => _tab;
        public bool ShowsReceivedRequests => _open && _view.IsOpen && _tab == FriendsTab.Requests && !_sentPage;

        /// <summary>Gifts tab on the RECEIVE page (banner "gifts arrived").</summary>
        public void OpenGifts(bool receive)
        {
            _giftReceive = receive;
            Open(FriendsTab.Gifts);
        }

        public void Open(FriendsTab? tab = null)
        {
            if (tab.HasValue)
            {
                SaveScroll();
                _tab = tab.Value;
                if (_tab == FriendsTab.Requests) _sentPage = false;
                if (_tab == FriendsTab.Gifts) _ = _social.Gifts.RefreshAsync(false);
            }

            if (!_open)
            {
                _open = true;
                _view.RequestOpen();
                _view.SetTab(_tab, false);
                _ = RefreshAsync(false);
            }
            else
            {
                _view.SetTab(_tab, true);
            }

            _dirty = true;
            Tick();
        }

        public void Close()
        {
            if (!_open) return;
            SaveScroll();
            _open = false;
            _social.Directory.CancelPending();
            _view.Close();
        }

        /// <summary>Account changed: nothing of the previous account may stay on screen.</summary>
        public void ResetForAccount()
        {
            Array.Clear(_scroll, 0, _scroll.Length);
            _filter = string.Empty;
            _openedOnce = false;
            _openError = SocialErrorCode.None;
            _working = false;
            _giftBusy.Clear();
            _giftBulkBusy = false;
            _view.ClearInputs();
            _view.List.SetModels(Array.Empty<SocialRowModel>(), true);
            if (_open) Close();
        }

        public void Dispose()
        {
            _view.CloseClicked -= Close;
            _view.RefreshClicked -= HandleRefresh;
            _view.PrivacyClicked -= HandlePrivacy;
            _view.IdentityClicked -= HandleIdentity;
            _view.CopyClicked -= HandleCopy;
            _view.ShareClicked -= HandleShare;
            _view.TabClicked -= HandleTab;
            _view.FilterChanged -= HandleFilter;
            _view.SortClicked -= HandleSort;
            _view.SearchChanged -= HandleSearchChanged;
            _view.SearchSubmitted -= HandleSearchSubmitted;
            _view.RequestPageClicked -= HandleRequestPage;
            _view.StateButtonClicked -= HandleStateButton;
            _view.GiftPageClicked -= HandleGiftPage;
            _view.GiftBulkClicked -= HandleGiftBulk;
            if (_view.List != null)
            {
                _view.List.RowCommanded -= HandleRow;
                _view.List.NearEnd -= HandleNearEnd;
            }

            _social.Relationships.Changed -= MarkDirty;
            _social.Profiles.Changed -= MarkDirty;
            _social.Directory.Changed -= MarkDirty;
            _social.Notifications.PendingRequestsChanged -= MarkDirty;
            _social.Gifts.Changed -= MarkDirty;
            _open = false;
        }

        public void MarkDirty() => _dirty = true;

        public void Tick()
        {
            if (!_open || !_view.IsOpen) return;
            CheckState();
            if (_cardsWanted && Time.unscaledTime >= _nextCards) _dirty = true; // a visible person still has no card
            if (_tab == FriendsTab.Gifts && Time.unscaledTime >= _nextSecond)
            {
                _nextSecond = Time.unscaledTime + 1f; // countdowns
                _dirty = true;
            }

            if (!_dirty) return;
            _dirty = false;
            Render();
        }

        /// <summary>Losing or regaining the network raises no event: compared twice a second while open.</summary>
        private void CheckState()
        {
            if (Time.unscaledTime < _nextStateCheck) return;
            _nextStateCheck = Time.unscaledTime + 0.5f;
            SocialServiceState state = _social.State;
            if (state == _shownState) return;
            _shownState = state;
            _dirty = true;
        }

        // ------------------------------------------------------------------ drawing

        private void Render()
        {
            SocialServiceState state = _social.State;
            PublicProfile me = _social.Profiles.Me;
            string code = _social.Profiles.FriendCode;
            string name = me != null && !string.IsNullOrEmpty(me.DisplayName) ? me.DisplayName : _names != null ? _names.CommanderName : "Commander";
            _view.SetIdentity(name, me != null ? me.Tag : _names?.NameTag, code ?? _text.T("social.code.loading", "Connecting..."), _avatar(me != null ? me.AvatarId : 0), code != null);
            _view.SetIdentityFrame(me != null && _view.List.FrameOf != null ? _view.List.FrameOf(me.Frame) : null); // the frame equipped in Edit Profile
            _view.SetRequestBadge(_social.Notifications.PendingRequests);
            _view.SetGiftBadge(_social.Gifts.Claimable);
            _view.SetRefreshing(_working);
            bool offline = state == SocialServiceState.Offline;
            _view.SetStatus(state == SocialServiceState.Ready ? _text.T("social.state.online", "ONLINE")
                    : offline ? _text.T("social.state.offline", "OFFLINE")
                    : state == SocialServiceState.Connecting ? _text.T("social.state.connecting", "CONNECTING...")
                    : _text.T("social.state.unavailable", "UNAVAILABLE"),
                state == SocialServiceState.Ready ? SocialText.Online : state == SocialServiceState.Connecting ? SocialText.Muted : SocialText.Error);
            _view.SetOffline(offline && _social.Relationships.IsLoaded ? _text.T("social.offline.strip", "Offline - showing saved data. Actions are unavailable.") : null);
            _rows.Clear();
            switch (_tab)
            {
                case FriendsTab.Friends: RenderFriends(); break;
                case FriendsTab.Add: RenderSearch(); break;
                case FriendsTab.Requests: RenderRequests(); break;
                case FriendsTab.Gifts: RenderGifts(); break;
                default: RenderBlocked(); break;
            }

            if (_tab != FriendsTab.Gifts) _view.SetGiftBulk(null, false, false);
            foreach (SocialRowModel row in _rows) row.Locked = offline;
            _view.List.SetModels(_rows.ToArray(), _resetScroll);
            if (_resetScroll) _view.List.ScrollOffset = _scroll[ScrollIndex];
            _resetScroll = false;
        }

        private void RenderFriends()
        {
            SocialRelationshipService r = _social.Relationships;
            List<SocialPerson> people = SocialRows.SortFriends(r.Friends, _sort, _filter);
            int online = 0;
            foreach (SocialPerson p in r.Friends)
            {
                if (SocialRows.IsOnline(p)) online++;
            }

            foreach (SocialPerson p in people) _rows.Add(SocialRows.Friend(p, _text, r.IsBusy(p.MemberId)));
            SocialLimits limits = _social.Profiles.Limits;
            string count = limits != null ? r.Friends.Count + "/" + limits.MaxFriends : r.Friends.Count.ToString();
            _view.SetHeader(r.IsLoaded ? _text.F("social.friends.count", "My Friends ({0})", count) : _text.T("social.friends.title", "My Friends"),
                r.IsLoaded && _social.State == SocialServiceState.Ready ? _text.F("social.friends.online", "{0} Online", online) : string.Empty);
            _view.SetSort(_sort == FriendSort.Level ? _text.T("social.sort.level", "SORT: LEVEL") : _sort == FriendSort.Power ? _text.T("social.sort.power", "SORT: POWER") : _text.T("social.sort.name", "SORT: NAME"));
            if (!ListState(r.Friends.Count == 0 ? _text.T("social.empty.friends", "Your galaxy is a little quiet.\nAdd some friends!") : null, r.Friends.Count == 0 ? _text.T("social.empty.friends.btn", "ADD FRIENDS") : null))
            {
                if (people.Count == 0) _view.SetState(_text.T("social.filter.none", "No friend matches that filter."), false, null);
            }

            LoadCards(r.Friends);
        }

        private void RenderRequests()
        {
            SocialRelationshipService r = _social.Relationships;
            _view.SetRequestPage(_sentPage, _text.F("social.req.received", "RECEIVED ({0})", r.Incoming.Count), _text.F("social.req.sent", "SENT ({0})", r.Outgoing.Count));
            IReadOnlyList<SocialPerson> people = _sentPage ? r.Outgoing : r.Incoming;
            foreach (SocialPerson p in people) _rows.Add(_sentPage ? SocialRows.Sent(p, _text, r.IsBusy(p.MemberId)) : SocialRows.Received(p, _text, r.IsBusy(p.MemberId)));
            _view.SetHeader(_text.T("social.req.hint", "Tap a commander to view their profile"), string.Empty);
            ListState(people.Count > 0 ? null : _sentPage ? _text.T("social.empty.sent", "No sent requests.") : _text.T("social.empty.requests", "No pending friend requests."), null);
            LoadCards(people);
        }

        private void RenderBlocked()
        {
            SocialRelationshipService r = _social.Relationships;
            foreach (SocialPerson p in r.Blocked) _rows.Add(SocialRows.BlockedPlayer(p, _text, r.IsBusy(p.MemberId)));
            SocialLimits limits = _social.Profiles.Limits;
            _view.SetHeader(r.IsLoaded ? _text.F("social.blocked.count", "Blocked players ({0})", limits != null ? r.Blocked.Count + "/" + limits.MaxBlocks : r.Blocked.Count.ToString()) : string.Empty, string.Empty);
            ListState(r.Blocked.Count > 0 ? null : _text.T("social.empty.blocked", "You haven't blocked any players."), null);
            LoadCards(r.Blocked);
        }

        private void RenderSearch()
        {
            PlayerDirectoryService d = _social.Directory;
            SocialRelationshipService r = _social.Relationships;
            foreach (PublicProfile p in d.Results)
            {
                // the live list wins over the state the search answered with (accepted / removed meanwhile)
                RelationshipState live = p.Relationship == RelationshipState.Self ? RelationshipState.Self : r.StateOfHandle(p.Handle);
                RelationshipState state = live == RelationshipState.Unknown ? p.Relationship : live;
                _rows.Add(SocialRows.SearchResult(p, state, _text, r.IsBusy(p.FriendCode)));
            }

            string more = d.IsLoadingMore ? _text.T("social.search.more", "Loading more...") : string.Empty;
            _view.SetHeader(d.State == DirectoryState.Results ? _text.F("social.search.results", "{0} commanders found", d.Results.Count + (d.HasMore ? "+" : string.Empty)) : _text.T("social.search.title", "Find commanders"), more);
            switch (d.State)
            {
                case DirectoryState.Results: _view.SetState(null, false, null); break;
                case DirectoryState.Typing:
                case DirectoryState.Searching: _view.SetState(_text.T("social.search.busy", "Scanning the galaxy..."), true, null); break;
                case DirectoryState.NoResults: _view.SetState(_text.T("social.empty.search", "No players found.\nTry another name or Friend Code."), false, null); break;
                case DirectoryState.Error:
                    bool retry = d.Error != SocialErrorCode.InvalidSearchQuery && d.Error != SocialErrorCode.FeatureDisabled;
                    _view.SetState(_text.ErrorFor(d.Error), false, retry ? _text.T("common.retry", "RETRY") : null);
                    break;
                default:
                    _view.SetState(_text.T("social.search.idle", "Search by Friend Code, by full name with tag\n(Nova#12345), or by the beginning of a name."), false, null);
                    break;
            }
        }

        private void RenderGifts()
        {
            GiftService g = _social.Gifts;
            GiftOverview o = g.Overview;
            _view.SetGiftPage(_giftReceive, _text.T("social.gift.page.send", "SEND"),
                o != null && o.Claimable > 0 ? _text.F("social.gift.page.receivecount", "RECEIVE ({0})", o.Claimable) : _text.T("social.gift.page.receive", "RECEIVE"));
            if (o == null)
            {
                _view.SetHeader(_text.T("social.gift.title", "Energy Gifts"), string.Empty);
                _view.SetGiftBulk(null, false, false);
                SocialErrorCode e = g.LastError != SocialErrorCode.None ? g.LastError : _social.State == SocialServiceState.Offline ? SocialErrorCode.NetworkUnavailable : SocialErrorCode.None;
                if (e == SocialErrorCode.None || e == SocialErrorCode.OperationCancelled) _view.SetState(_text.T("social.gift.loading", "Opening the gift bay..."), true, null);
                else _view.SetState(_text.ErrorFor(e), false, _text.T("common.retry", "RETRY"));
                return;
            }

            string resets = _text.F("social.gift.resets", "Resets in {0}", SocialText.Span(o.ResetsUtc - g.ServerNow));
            if (!_giftReceive)
            {
                SocialRelationshipService r = _social.Relationships;
                List<SocialPerson> people = SocialRows.SortFriends(r.Friends, FriendSort.Name, string.Empty);
                people.Sort((a, b) => g.HasSentTo(a.MemberId).CompareTo(g.HasSentTo(b.MemberId))); // still to send first (stable)
                foreach (SocialPerson p in people)
                {
                    bool sent = g.HasSentTo(p.MemberId);
                    // spinner only on the row that was tapped; while any gift call runs the other rows are just not tappable
                    SocialRowModel m = SocialRows.GiftFriend(p, sent, o.Amount, _text, _giftBusy.Contains(p.MemberId));
                    m.Locked |= g.IsBusy && !m.Busy;
                    if (!sent && o.SendsLeft <= 0) SocialRows.MarkDailyLimit(m, _text); // the server would refuse it (daily_send_limit)
                    _rows.Add(m);
                }

                _view.SetHeader(_text.F("social.gift.sentcount", "Sent today: {0}/{1}", o.SentToday, o.MaxSend), resets);
                _view.SetHeaderProgress(o.MaxSend > 0 ? o.SentToday / (float)o.MaxSend : -1f);
                int canSend = 0;
                foreach (SocialPerson p in r.Friends) if (!g.HasSentTo(p.MemberId)) canSend++;
                canSend = Mathf.Min(canSend, o.SendsLeft);
                _view.SetGiftBulk(r.Friends.Count > 0 ? _text.F("social.gift.sendall", "SEND ALL ({0})", canSend) : null, canSend > 0 && _social.State == SocialServiceState.Ready, _giftBulkBusy);
                if (!ListState(r.Friends.Count == 0 ? _text.T("social.gift.empty.send", "Add friends to send them energy every day.") : null,
                        r.Friends.Count == 0 ? _text.T("social.empty.friends.btn", "ADD FRIENDS") : null)) _view.SetState(null, false, null);
                LoadCards(r.Friends);
                return;
            }

            DateTime now = g.ServerNow;
            bool limit = o.ClaimsLeft <= 0 || o.EnergyLeft <= 0;
            foreach (EnergyGift gift in o.Inbox)
            {
                SocialRowModel m = SocialRows.GiftReceived(gift, FriendOf(gift.SenderMemberId), now, _text, _giftBusy.Contains(gift.Id));
                m.Locked |= g.IsBusy && !m.Busy;
                if (limit && gift.Status == GiftStatus.Pending) SocialRows.MarkDailyLimit(m, _text); // the server would refuse the claim
                _rows.Add(m);
            }

            _view.SetHeader(_text.F("social.gift.claimcount", "Claimed {0}/{1}  -  Energy {2}/{3}", o.ClaimedToday, o.MaxClaim, o.EnergyToday, o.MaxEnergy), resets);
            _view.SetHeaderProgress(o.MaxClaim > 0 ? o.ClaimedToday / (float)o.MaxClaim : -1f);
            _view.SetGiftBulk(o.Claimable > 0 ? _text.F("social.gift.claimall", "CLAIM ALL ({0})", o.Claimable) : null,
                o.ClaimsLeft > 0 && o.EnergyLeft > 0 && _social.State == SocialServiceState.Ready, _giftBulkBusy);
            _view.SetState(o.Inbox.Count == 0 ? _text.F("social.gift.empty.receive", "No gifts yet.\nFriends can send you +{0} energy every day.", o.Amount) : null, false, null);
        }

        /// <summary>The sender of a gift while still in the friends list (its card carries the current avatar / frame).</summary>
        private SocialPerson FriendOf(string memberId)
        {
            if (string.IsNullOrEmpty(memberId)) return null;
            foreach (SocialPerson p in _social.Relationships.Friends)
            {
                if (p.MemberId == memberId) return p;
            }

            return null;
        }

        /// <summary>Loading / error / empty handling shared by the list tabs. True = the state area is showing.</summary>
        private bool ListState(string empty, string emptyButton)
        {
            if (_social.Relationships.IsLoaded)
            {
                _view.SetState(empty, false, emptyButton);
                return !string.IsNullOrEmpty(empty);
            }

            SocialErrorCode error = _openError != SocialErrorCode.None ? _openError : _social.State == SocialServiceState.Offline ? SocialErrorCode.NetworkUnavailable : SocialErrorCode.None;
            if (_working || error == SocialErrorCode.None) _view.SetState(_text.T("social.loading", "Contacting your friends..."), true, null);
            else _view.SetState(_text.ErrorFor(error), false, _text.T("common.retry", "RETRY"));
            return true;
        }

        private void LoadCards(IReadOnlyList<SocialPerson> people)
        {
            _cardsWanted = false;
            foreach (SocialPerson p in people) _cardsWanted |= p.Profile == null;
            if (people.Count == 0 || Time.unscaledTime < _nextCards || _social.State != SocialServiceState.Ready) return;
            _nextCards = Time.unscaledTime + _cardDelay;
            _cardDelay = _cardsWanted ? Mathf.Min(CardRetryMax, _cardDelay * 2f) : CardRetrySeconds; // a card that never comes is asked for less and less
            _ = _social.Relationships.LoadCardsAsync(people);
        }

        // ------------------------------------------------------------------ actions

        private async Task RefreshAsync(bool force)
        {
            if (_working) return;
            _working = true;
            _dirty = true;
            SocialSession session = _social.Sessions.Current;
            if (_tab == FriendsTab.Gifts) _ = _social.Gifts.RefreshAsync(force);
            SocialResult r = force && _openedOnce ? await _social.RefreshAsync(true) : await _social.OpenAsync();
            if (session != _social.Sessions.Current) return;
            _working = false;
            _openedOnce |= r.Succeeded;
            _openError = r.Error == SocialErrorCode.Busy || r.Error == SocialErrorCode.OperationCancelled ? SocialErrorCode.None : r.Error;
            _nextCards = 0f;
            _cardDelay = CardRetrySeconds;
            _dirty = true;
            if (force && _open) _toast?.Invoke(r.Succeeded ? _text.T("social.toast.refreshed", "Friends list updated.") : _text.ErrorFor(r.Error, r.Reason), r.Succeeded);
        }

        private void HandleRefresh() => _ = RefreshAsync(true);
        private void HandlePrivacy() => PrivacyRequested?.Invoke();
        private void HandleIdentity() => SelfProfileRequested?.Invoke();

        private void HandleCopy()
        {
            string code = _social.Profiles.FriendCode;
            if (code == null) return;
            _toast?.Invoke(CopyCode(code) ? _text.T("social.toast.copied", "Friend Code copied.") : _text.T("social.toast.copyfail", "The code could not be copied."), true);
        }

        private void HandleShare() => ShareCode(_social.Profiles.FriendCode, _text, _toast);

        internal static bool CopyCode(string code)
        {
            try
            {
                GUIUtility.systemCopyBuffer = code;
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        internal static void ShareCode(string code, SocialText text, Action<string, bool> toast)
        {
            if (string.IsNullOrEmpty(code)) return;
            string message = text.F("social.share.text", "Add me as a friend in {0}!\nMy Friend Code: {1}", Application.productName, code);
            if (NativeTextShare.TryShare(message, text.T("social.share.title", "Share Friend Code"))) return;
            toast?.Invoke(CopyCode(message) ? text.T("social.toast.invite", "Invitation copied.") : text.T("social.toast.copyfail", "The code could not be copied."), true);
        }

        private void HandleTab(FriendsTab tab)
        {
            if (tab == _tab) return;
            SaveScroll();
            if (_tab == FriendsTab.Add) _social.Directory.CancelPending();
            _tab = tab;
            _resetScroll = true;
            _nextCards = 0f;
            _cardDelay = CardRetrySeconds;
            _view.SetTab(tab, true);
            _dirty = true;
            if (tab != FriendsTab.Add && _social.Relationships.IsLoaded) _ = _social.RefreshAsync(false);
            if (tab == FriendsTab.Gifts) _ = _social.Gifts.RefreshAsync(false);
            if (tab == FriendsTab.Add && _social.Directory.State == DirectoryState.Idle && _view.SearchInput.Length > 0) HandleSearchChanged(_view.SearchInput);
            Tick();
        }

        private void HandleRequestPage(bool sent)
        {
            if (sent == _sentPage) return;
            SaveScroll();
            _sentPage = sent;
            _resetScroll = true;
            _nextCards = 0f;
            _cardDelay = CardRetrySeconds;
            _dirty = true;
            Tick();
        }

        private void HandleFilter(string value)
        {
            _filter = value ?? string.Empty;
            _dirty = true;
        }

        private void HandleSort()
        {
            _sort = (FriendSort)(((int)_sort + 1) % 3);
            _dirty = true;
        }

        private void HandleSearchChanged(string value) => _ = _social.Directory.SearchAsync(value);
        private void HandleSearchSubmitted(string value) => _ = _social.Directory.SearchAsync(value, true);

        private void HandleNearEnd()
        {
            if (_tab == FriendsTab.Add && _social.Directory.HasMore && !_social.Directory.IsLoadingMore && _social.Directory.Error == SocialErrorCode.None) _ = _social.Directory.LoadMoreAsync();
        }

        private void HandleStateButton()
        {
            if (_tab == FriendsTab.Add) HandleSearchSubmitted(_view.SearchInput);
            else if (_tab == FriendsTab.Gifts && _social.Gifts.Overview == null) _ = _social.Gifts.RefreshAsync(true);
            else if (_social.Relationships.IsLoaded) HandleTab(FriendsTab.Add); // empty friends list
            else _ = RefreshAsync(true);
        }

        private void HandleRow(SocialRowModel m, SocialRowCommand command)
        {
            SocialRowButton button = command == SocialRowCommand.Primary ? m.Primary : command == SocialRowCommand.Secondary ? m.Secondary : SocialRowButton.None;
            if (command == SocialRowCommand.OpenProfile) button = SocialRowButton.Profile;
            if (command == SocialRowCommand.Menu)
            {
                ShowMenu(m);
                return;
            }

            switch (button)
            {
                case SocialRowButton.Profile:
                    if (_tab == FriendsTab.Gifts && _giftReceive) OpenGiftSender(m);
                    else if (_tab != FriendsTab.Blocked) ProfileRequested?.Invoke(m.Target, Preview(m));
                    break;
                case SocialRowButton.SendGift: _ = SendGiftAsync(m); break;
                case SocialRowButton.Claim: _ = ClaimGiftAsync(m); break;
                case SocialRowButton.AddFriend: _ = ActAsync(SocialAction.Send, m); break;
                case SocialRowButton.Accept: _ = ActAsync(SocialAction.Accept, m); break;
                case SocialRowButton.Decline: _ = ActAsync(SocialAction.Decline, m); break;
                case SocialRowButton.Cancel: _ = ActAsync(SocialAction.Cancel, m); break;
                case SocialRowButton.Unblock:
                    _dialog.Show(_text.T("social.unblock.title", "UNBLOCK PLAYER?"), _text.F("social.unblock.body", "{0} will be able to find you and send you requests again. Your friendship is not restored.", m.Name),
                        _text.T("social.btn.cancel", "CANCEL"), new SocialDialogView.Option(_text.T("social.btn.unblock", "UNBLOCK"), false, () => _ = ActAsync(SocialAction.Unblock, m)));
                    break;
            }
        }

        private void OpenGiftSender(SocialRowModel m)
        {
            GiftOverview o = _social.Gifts.Overview;
            if (o == null) return;
            foreach (EnergyGift g in o.Inbox)
            {
                if (g.Id == m.Target && g.SenderMemberId != null) ProfileRequested?.Invoke(g.SenderMemberId, _social.Profiles.Cache.Find(g.SenderMemberId));
            }
        }

        private void HandleGiftPage(bool receive)
        {
            if (receive == _giftReceive) return;
            SaveScroll();
            _giftReceive = receive;
            _resetScroll = true;
            _dirty = true;
            Tick();
        }

        private void HandleGiftBulk()
        {
            if (_giftBulkBusy) return;
            _ = _giftReceive ? ClaimAllAsync() : SendAllAsync();
        }

        private async Task SendGiftAsync(SocialRowModel m)
        {
            if (!_giftBusy.Add(m.Target)) return;
            _dirty = true;
            SocialSession session = _social.Sessions.Current;
            GiftSendResult r = await _social.Gifts.SendAsync(new[] { m.Target });
            if (session != _social.Sessions.Current) return;
            _giftBusy.Remove(m.Target);
            _dirty = true;
            if (r.Succeeded && r.Sent > 0) _toast?.Invoke(_text.F("social.gift.toast.sent", "Energy gift sent to {0}!", m.Name), true);
            else _toast?.Invoke(GiftError(r.Error, r.Refused.Count > 0 ? r.Refused[0].Value : r.Reason), false);
        }

        private async Task SendAllAsync()
        {
            _giftBulkBusy = true;
            _dirty = true;
            SocialSession session = _social.Sessions.Current;
            GiftSendResult r = await _social.Gifts.SendAllAsync();
            if (session != _social.Sessions.Current) return;
            _giftBulkBusy = false;
            _dirty = true;
            if (r.Succeeded && r.Sent > 0) _toast?.Invoke(_text.F("social.gift.toast.sentall", "{0} energy gifts sent!", r.Sent), true);
            else _toast?.Invoke(GiftError(r.Error, r.Reason), false);
        }

        private async Task ClaimGiftAsync(SocialRowModel m)
        {
            if (!_giftBusy.Add(m.Target)) return;
            _dirty = true;
            SocialSession session = _social.Sessions.Current;
            GiftClaimResult r = await _social.Gifts.ClaimAsync(new[] { m.Target });
            if (session != _social.Sessions.Current) return;
            _giftBusy.Remove(m.Target);
            _dirty = true;
            ReportClaim(r);
        }

        private async Task ClaimAllAsync()
        {
            _giftBulkBusy = true;
            _dirty = true;
            SocialSession session = _social.Sessions.Current;
            GiftClaimResult r = await _social.Gifts.ClaimAsync(null);
            if (session != _social.Sessions.Current) return;
            _giftBulkBusy = false;
            _dirty = true;
            ReportClaim(r);
        }

        private void ReportClaim(GiftClaimResult r)
        {
            if (!r.Succeeded)
            {
                _toast?.Invoke(GiftError(r.Error, r.Reason), false);
                return;
            }

            string done = _text.F("social.gift.toast.claimed", "+{0} energy received!", r.Energy);
            if (r.Reason == "energy_full") done += " " + _text.T("social.gift.toast.full", "Energy full - the rest stays in your inbox.");
            else if (r.Reason == "daily_claim_limit" || r.Reason == "daily_energy_limit") done += " " + _text.T("social.gift.toast.limit", "Daily gift limit reached.");
            _toast?.Invoke(done, true);
        }

        private string GiftError(SocialErrorCode code, string reason)
        {
            if (reason == "target_inbox_full") return _text.T("social.err.giftinbox", "This friend's gift inbox is full.");
            if (reason == "delivery_pending") return _text.T("social.err.giftpending", "The gift is on its way and will arrive shortly.");
            if (reason == "already_sent") return _text.ErrorFor(SocialErrorCode.GiftAlreadySent);
            if (reason == "daily_send_limit") return _text.ErrorFor(SocialErrorCode.GiftLimitReached, reason);
            if (reason == "not_friends") return _text.T("social.err.giftfriends", "Gifts can only be sent to friends.");
            string e = _text.ErrorFor(code, reason);
            return string.IsNullOrEmpty(e) ? _text.T("social.err.generic", "Unable to connect. Please try again.") : e;
        }

        private PublicProfile Preview(SocialRowModel m)
        {
            foreach (PublicProfile p in _social.Directory.Results)
            {
                if (p.FriendCode == m.Target) return p;
            }

            return _social.Profiles.Cache.Find(m.Target);
        }

        private void ShowMenu(SocialRowModel m)
        {
            _dialog.Show(m.Name, null, _text.T("social.btn.cancel", "CANCEL"),
                new SocialDialogView.Option(_text.T("social.menu.profile", "VIEW PROFILE"), false, () => ProfileRequested?.Invoke(m.Target, Preview(m))),
                new SocialDialogView.Option(_text.T("social.menu.remove", "REMOVE FRIEND"), true, () => SocialConfirm.Remove(_dialog, _text, m.Name, () => _ = ActAsync(SocialAction.Remove, m))),
                new SocialDialogView.Option(_text.T("social.menu.block", "BLOCK PLAYER"), true, () => SocialConfirm.Block(_dialog, _text, m.Name, () => _ = ActAsync(SocialAction.Block, m))));
        }

        private async Task ActAsync(SocialAction action, SocialRowModel m)
        {
            SocialSession session = _social.Sessions.Current;
            SocialResult r = await _social.Relationships.ActAsync(action, m.Target);
            if (session != _social.Sessions.Current) return;
            _dirty = true;
            SocialConfirm.Report(action, r, m.Name, _text, _toast);
        }

        private int ScrollIndex => _tab == FriendsTab.Requests && _sentPage ? 5 : _tab == FriendsTab.Gifts && _giftReceive ? 6 : (int)_tab;
        private void SaveScroll() => _scroll[ScrollIndex] = _view.List.ScrollOffset;
    }

    /// <summary>Confirmations and result messages shared by the Friends Center and the public profile.</summary>
    public static class SocialConfirm
    {
        public static void Remove(SocialDialogView dialog, SocialText text, string name, Action yes) =>
            dialog.Show(text.T("social.remove.title", "REMOVE FRIEND?"), text.F("social.remove.body", "{0} will be removed from your friends list. They will not be notified.", name),
                text.T("social.btn.cancel", "CANCEL"), new SocialDialogView.Option(text.T("social.btn.remove", "REMOVE"), true, yes));

        public static void Block(SocialDialogView dialog, SocialText text, string name, Action yes) =>
            dialog.Show(text.T("social.block.title", "BLOCK PLAYER?"), text.F("social.block.body", "{0} won't be able to find you or send you requests. If you are friends, the friendship ends.", name),
                text.T("social.btn.cancel", "CANCEL"), new SocialDialogView.Option(text.T("social.btn.block", "BLOCK"), true, yes));

        public static void Report(SocialAction action, SocialResult r, string name, SocialText text, Action<string, bool> toast)
        {
            if (r.Succeeded)
            {
                string message;
                switch (action)
                {
                    case SocialAction.Send: message = r.Reason == "accepted" ? text.F("social.toast.friends", "You and {0} are now friends!", name) : text.T("social.toast.sent", "Friend request sent."); break;
                    case SocialAction.Accept: message = text.F("social.toast.friends", "You and {0} are now friends!", name); break;
                    case SocialAction.Decline: message = text.T("social.toast.declined", "Request declined."); break;
                    case SocialAction.Cancel: message = text.T("social.toast.cancelled", "Request cancelled."); break;
                    case SocialAction.Remove: message = text.T("social.toast.removed", "Friend removed."); break;
                    case SocialAction.Block: message = text.T("social.toast.blocked", "Player blocked."); break;
                    default: message = text.T("social.toast.unblocked", "Player unblocked."); break;
                }

                toast?.Invoke(message, true);
                return;
            }

            string error = text.ErrorFor(r.Error, r.Reason);
            if (!string.IsNullOrEmpty(error)) toast?.Invoke(error, false);
        }
    }
}
