using System;
using System.Threading;
using System.Threading.Tasks;
using AlienDefense.Online.Social;
using UnityEngine;

namespace AlienDefense.UI.Social
{
    /// <summary>The one public profile controller of the game (friends, search, requests, rankings, self). Shows what is already
    /// known at once, then the server's answer; unavailable values say so and are never 0. It offers only actions that are
    /// valid for the current relationship and never edits another player's data.</summary>
    public sealed class PublicProfilePresenter
    {
        private readonly PublicProfileView _view;
        private readonly SocialService _social;
        private readonly SocialText _text;
        private readonly SocialDialogView _dialog;
        private readonly Func<int, Sprite> _avatar;
        private readonly Action<string, bool> _toast;
        private readonly int _campaignLevels;
        private CancellationTokenSource _loading;
        private string _target;
        private string _busyTarget;
        private string _knownName;
        private PublicProfile _profile;
        private bool _self;
        private bool _stale;
        private bool _dirty;
        private SocialServiceState _shownState;
        private float _nextStateCheck;
        private SocialErrorCode _error;

        public PublicProfilePresenter(PublicProfileView view, SocialService social, SocialText text, SocialDialogView dialog, Func<int, Sprite> avatar,
            int campaignLevels, Action<string, bool> toast)
        {
            _view = view;
            _social = social;
            _text = text;
            _dialog = dialog;
            _avatar = avatar;
            _campaignLevels = campaignLevels;
            _toast = toast;
            _view.CloseClicked += Close;
            _view.CopyClicked += HandleCopy;
            _view.PrimaryClicked += HandlePrimary;
            _view.SecondaryClicked += HandleSecondary;
            _view.BlockClicked += HandleBlock;
            _view.RetryClicked += HandleRetry;
            _view.HonorsClicked += HandleHonors;
            _social.Relationships.Changed += MarkDirty;
            _social.Profiles.Changed += MarkDirty;
        }

        public event Action EditProfileRequested;
        public event Action PrivacyRequested;

        /// <summary>Own profile: HONORS opens the Hall of Honor (titles, frames, showcase).</summary>
        public event Action HonorsRequested;

        /// <summary>Phase 3 art (frames, emblems); null = no cosmetics drawn.</summary>
        public CosmeticArtLibrary Art { get; set; }
        public Func<string, Sprite> Emblem { get; set; }

        /// <summary>Official honor badge (group, tier, hidden secret) - the Galactic Missions art; null = use the emblem.</summary>
        public Func<string, AlienDefense.Missions.MissionTier, bool, Sprite> Badge { get; set; }

        public bool IsOpen => _view.IsOpen;

        /// <summary><paramref name="target"/>: Friend Code, unique handle or a member id from the lists.</summary>
        public void Open(string target, PublicProfile preview) => Open(target, preview, null);

        /// <summary><paramref name="knownName"/>: the public name the previous list already showed.</summary>
        public void Open(string target, PublicProfile preview, string knownName)
        {
            if (string.IsNullOrEmpty(target)) return;
            _knownName = knownName;
            _self = IsSelf(target);
            _target = _self ? _social.Profiles.FriendCode ?? target : target;
            _profile = _self ? _social.Profiles.Me : preview ?? _social.Profiles.Cache.Find(target);
            Begin();
        }

        public void OpenSelf()
        {
            _self = true;
            _knownName = null;
            _target = _social.Profiles.FriendCode;
            _profile = _social.Profiles.Me;
            Begin();
        }

        public void Close()
        {
            Cancel();
            _target = null;
            _profile = null;
            _view.Hide();
        }

        public void ResetForAccount() => Close();

        public void Dispose()
        {
            Cancel();
            _view.CloseClicked -= Close;
            _view.CopyClicked -= HandleCopy;
            _view.PrimaryClicked -= HandlePrimary;
            _view.SecondaryClicked -= HandleSecondary;
            _view.BlockClicked -= HandleBlock;
            _view.RetryClicked -= HandleRetry;
            _view.HonorsClicked -= HandleHonors;
            _social.Relationships.Changed -= MarkDirty;
            _social.Profiles.Changed -= MarkDirty;
        }

        public void Tick()
        {
            if (!IsOpen) return;
            CheckState();
            if (!_dirty) return;
            _dirty = false;
            Render();
        }

        private void MarkDirty() => _dirty = true;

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

        private bool IsSelf(string target)
        {
            PublicProfile me = _social.Profiles.Me;
            return target == _social.Sessions.Current.PlayerId || me != null && (target == me.FriendCode || string.Equals(target, me.Handle, StringComparison.OrdinalIgnoreCase));
        }

        private void Begin()
        {
            Cancel();
            _error = SocialErrorCode.None;
            _stale = false;
            _busyTarget = null;
            _view.Show();
            Render();
            _ = LoadAsync();
        }

        private async Task LoadAsync()
        {
            Cancel();
            var cts = new CancellationTokenSource();
            _loading = cts;
            _error = SocialErrorCode.None;
            _dirty = true;
            if (_target == null)
            {
                SocialResult registered = await _social.Profiles.EnsureRegisteredAsync();
                if (cts.IsCancellationRequested) return;
                _target = _social.Profiles.FriendCode;
                if (_target == null)
                {
                    Finish(cts, registered.Error == SocialErrorCode.None ? SocialErrorCode.ServiceUnavailable : registered.Error);
                    return;
                }
            }

            SocialResult<PublicProfile> r = await _social.Profiles.GetAsync(_target, true, cts.Token);
            if (cts.IsCancellationRequested || cts != _loading) return; // closed, another profile or another account
            if (r.Succeeded)
            {
                _profile = r.Value;
                _stale = r.IsStale;
                if (r.Value.Relationship == RelationshipState.Self) _self = true;
            }
            else if (r.Error == SocialErrorCode.PlayerNotFound || r.Error == SocialErrorCode.ProfileUnavailable)
            {
                _profile = null; // a definite answer: nothing of an earlier copy stays on screen
            }

            Finish(cts, r.Succeeded ? SocialErrorCode.None : r.Error);
        }

        private void Finish(CancellationTokenSource cts, SocialErrorCode error)
        {
            if (cts != _loading) return;
            _loading = null;
            _error = error;
            _dirty = true;
        }

        private void Cancel()
        {
            CancellationTokenSource old = _loading;
            _loading = null;
            old?.Cancel();
        }

        // ------------------------------------------------------------------ drawing

        private RelationshipState State()
        {
            if (_self) return RelationshipState.Self;
            if (_profile == null) return RelationshipState.Unknown;
            RelationshipState live = !string.IsNullOrEmpty(_profile.MemberId) ? _social.Relationships.StateOf(_profile.MemberId) : _social.Relationships.StateOfHandle(_profile.Handle);
            return live != RelationshipState.Unknown ? live : _profile.Relationship;
        }

        private void Render()
        {
            bool loading = _loading != null;
            PublicProfile p = _profile;
            RelationshipState state = State();
            if (p == null)
            {
                _view.SetHero(_avatar(0), !string.IsNullOrEmpty(_knownName) ? _knownName : _text.T("social.profile.commander", "Commander"), null, null, string.Empty, null, SocialText.Muted, false);
                _view.SetCosmetics(Art != null ? Art.Frame(null) : null, null, Color.white, null, _self);
                _view.SetDetails(false, null);
                _view.SetFootnote(null);
                _view.SetState(loading ? _text.T("social.profile.loading", "Loading profile...") : UnavailableText(), loading, !loading && Retryable(_error));
                _view.SetActions(null, null, PublicProfileView.Tone.Gray, null, PublicProfileView.Tone.Gray, null, false);
                return;
            }

            bool friend = state == RelationshipState.Friends;
            SocialPresence presence = friend ? _social.Presence.Of(p.MemberId) : SocialPresence.Unknown;
            _view.SetHero(_avatar(p.AvatarId), p.DisplayName, p.Tag, p.FriendCode, p.HasDetails ? _text.F("social.profile.level", "Level {0}", p.Level.HasValue ? p.Level.Value.ToString() : "-") : string.Empty,
                _text.Presence(presence), SocialText.PresenceColor(presence), friend);
            RenderCosmetics(p);
            if (!p.HasDetails)
            {
                _view.SetDetails(false, null);
                _view.SetFootnote(null);
                _view.SetState(loading ? _text.T("social.profile.loading", "Loading profile...") : _text.T("social.profile.private", "This commander keeps their statistics private."), loading, false);
            }
            else
            {
                _view.SetState(null, false, false);
                _view.SetDetails(true, _text.Number(p.Power));
                RenderStats(p, loading);
                _view.SetFootnote(_stale ? _text.T("social.profile.stale", "Saved copy - connect to update.") : _error != SocialErrorCode.None ? _text.ErrorFor(_error) : null);
            }

            RenderActions(p, state);
        }

        private void RenderCosmetics(PublicProfile p)
        {
            CosmeticDefinition title = CosmeticCatalog.Find(p.Title);
            Sprite[] pins = null;
            if (p.HasDetails && p.Showcase != null && p.Showcase.Count > 0 && Emblem != null)
            {
                pins = new Sprite[p.Showcase.Count];
                for (int i = 0; i < pins.Length; i++)
                {
                    Sprite official = Badge?.Invoke(GroupOf(p.Showcase[i]), TierOf(p.Showcase[i]), false);
                    pins[i] = official != null ? official : Emblem(GroupOf(p.Showcase[i]));
                }
            }

            string titleName = title != null && title.Kind == CosmeticKind.Title ? title.Name : null;
            if (!string.IsNullOrEmpty(p.ClanTag)) titleName = (string.IsNullOrEmpty(titleName) ? string.Empty : titleName + "  -  ") + "[" + p.ClanTag + "] " + p.ClanName; // Phase 5 clan badge
            _view.SetCosmetics(Art != null ? Art.Frame(p.Frame) : null, titleName,
                title != null ? CosmeticCatalog.RarityColor(title.Rarity) : Color.white, pins, _self && HonorsRequested != null);
        }

        /// <summary>"a_zombie_exterminator_3" -> Gold; single achievements (no tier digit) count as Bronze, like the Missions screen.</summary>
        public static AlienDefense.Missions.MissionTier TierOf(string achievementId)
        {
            if (string.IsNullOrEmpty(achievementId) || achievementId.Length < 3 || achievementId[achievementId.Length - 2] != (char)95) return AlienDefense.Missions.MissionTier.Bronze;
            int t = achievementId[achievementId.Length - 1] - (char)48;
            return t >= 1 && t <= 4 ? (AlienDefense.Missions.MissionTier)t : AlienDefense.Missions.MissionTier.Bronze;
        }

        /// <summary>"a_zombie_exterminator_3" -> "zombie_exterminator"; single achievements keep their id.</summary>
        public static string GroupOf(string achievementId)
        {
            if (string.IsNullOrEmpty(achievementId) || !achievementId.StartsWith("a_", StringComparison.Ordinal)) return achievementId;
            int last = achievementId.LastIndexOf('_');
            return last > 2 && last == achievementId.Length - 2 && char.IsDigit(achievementId[last + 1]) ? achievementId.Substring(2, last - 2) : achievementId;
        }

        private void HandleHonors() => HonorsRequested?.Invoke();

        private void RenderStats(PublicProfile p, bool loading)
        {
            CampaignLine(p);
            Stat(PublicProfileView.Stat.Campaign, p.HighestLevel, v => v > 0 ? _text.F("social.profile.levelval", "Level {0}", v) : _text.T("social.profile.nolevel", "None yet"));
            string wait = loading ? "..." : _text.T("social.unavailable", "Unavailable");
            _view.SetStat(PublicProfileView.Stat.Rank, p.CampaignRank.HasValue ? "#" + p.CampaignRank.Value.ToString("N0") : p.IsComplete ? _text.T("social.profile.unranked", "Unranked") : wait, p.CampaignRank.HasValue);
            Stat(PublicProfileView.Stat.Zombies, p.ZombiesDefeated, v => v.ToString("N0"));
            Stat(PublicProfileView.Stat.Victories, p.Victories, v => v.ToString("N0"));
            Stat(PublicProfileView.Stat.Achievements, p.Achievements, v => v.ToString("N0"));
            int? friends = _self && _social.Relationships.IsLoaded ? _social.Relationships.Friends.Count : p.FriendCount;
            _view.SetStat(PublicProfileView.Stat.Friends, friends.HasValue ? friends.Value.ToString() : wait, friends.HasValue);
        }

        /// <summary>"n / total levels completed" with a bar. A count above this build's campaign (other client version, or test
        /// data) is shown as it is - "n levels completed", no bar - and logged, never clamped into a misleading full bar.</summary>
        private void CampaignLine(PublicProfile p)
        {
            if (!p.LevelsCompleted.HasValue || _campaignLevels <= 0)
            {
                _view.SetCampaign(-1f, string.Empty);
                return;
            }

            int done = p.LevelsCompleted.Value;
            if (done > _campaignLevels)
            {
                Debug.LogWarning("[Social] public profile reports " + done + " levels completed but this campaign has " + _campaignLevels + " (newer catalog or test data)");
                _view.SetCampaign(-1f, _text.F("social.profile.progress.count", "{0} levels completed", done));
                return;
            }

            _view.SetCampaign(done / (float)_campaignLevels, _text.F("social.profile.progress", "{0} / {1} levels completed", done, _campaignLevels));
        }

        private void Stat(PublicProfileView.Stat stat, int? value, Func<int, string> format) =>
            _view.SetStat(stat, value.HasValue ? format(value.Value) : _text.T("social.unavailable", "Unavailable"), value.HasValue);

        private void RenderActions(PublicProfile p, RelationshipState state)
        {
            bool busy = _busyTarget != null;
            bool locked = state != RelationshipState.Self && _social.State == SocialServiceState.Offline; // actions need the server
            _view.SetLocked(locked);
            string block = _text.T("social.menu.block", "BLOCK PLAYER");
            switch (state)
            {
                case RelationshipState.Self:
                    _view.SetActions(null, _text.T("social.btn.edit", "EDIT PROFILE"), PublicProfileView.Tone.Blue, _text.T("social.btn.privacy", "PRIVACY"), PublicProfileView.Tone.Gray, null, busy);
                    break;
                case RelationshipState.None:
                    _view.SetActions(null, _text.T("social.btn.add", "ADD FRIEND"), PublicProfileView.Tone.Green, null, PublicProfileView.Tone.Gray, block, busy);
                    break;
                case RelationshipState.OutgoingPending:
                    _view.SetActions(_text.T("social.rel.sent", "Friend request sent"), _text.T("social.btn.cancelreq", "CANCEL REQUEST"), PublicProfileView.Tone.Gray, null, PublicProfileView.Tone.Gray, block, busy);
                    break;
                case RelationshipState.IncomingPending:
                    _view.SetActions(_text.T("social.row.wants", "Wants to be your friend"), _text.T("social.btn.accept", "ACCEPT"), PublicProfileView.Tone.Green, _text.T("social.btn.decline", "DECLINE"), PublicProfileView.Tone.Red, block, busy);
                    break;
                case RelationshipState.Friends:
                    _view.SetActions(_text.T("social.rel.friends", "You are friends"), _text.T("social.menu.remove", "REMOVE FRIEND"), PublicProfileView.Tone.Red, null, PublicProfileView.Tone.Gray, block, busy);
                    break;
                case RelationshipState.Blocked:
                    _view.SetActions(_text.T("social.row.blocked", "Blocked"), _text.T("social.btn.unblock", "UNBLOCK"), PublicProfileView.Tone.Gray, null, PublicProfileView.Tone.Gray, null, busy);
                    break;
                default:
                    _view.SetActions(null, null, PublicProfileView.Tone.Gray, null, PublicProfileView.Tone.Gray, null, busy);
                    break;
            }
        }

        private string UnavailableText() => _error == SocialErrorCode.PlayerNotFound || _error == SocialErrorCode.ProfileUnavailable || _error == SocialErrorCode.None
            ? _text.T("social.err.profile", "This profile is currently unavailable.")
            : _text.ErrorFor(_error);

        private static bool Retryable(SocialErrorCode e) => e != SocialErrorCode.None && e != SocialErrorCode.PlayerNotFound && e != SocialErrorCode.ProfileUnavailable && e != SocialErrorCode.FeatureDisabled;

        // ------------------------------------------------------------------ actions

        private void HandleRetry() => _ = LoadAsync();

        private void HandleCopy()
        {
            if (_profile == null || string.IsNullOrEmpty(_profile.FriendCode)) return;
            bool ok = FriendsCenterPresenter.CopyCode(_profile.FriendCode);
            _toast?.Invoke(ok ? _text.T("social.toast.copied", "Friend Code copied.") : _text.T("social.toast.copyfail", "The code could not be copied."), ok);
        }

        private void HandlePrimary()
        {
            PublicProfile p = _profile;
            if (p == null) return;
            switch (State())
            {
                case RelationshipState.Self: EditProfileRequested?.Invoke(); break;
                case RelationshipState.None: _ = ActAsync(SocialAction.Send); break;
                case RelationshipState.OutgoingPending: _ = ActAsync(SocialAction.Cancel); break;
                case RelationshipState.IncomingPending: _ = ActAsync(SocialAction.Accept); break;
                case RelationshipState.Friends: SocialConfirm.Remove(_dialog, _text, p.DisplayName, () => _ = ActAsync(SocialAction.Remove)); break;
                case RelationshipState.Blocked: _ = ActAsync(SocialAction.Unblock); break;
            }
        }

        private void HandleSecondary()
        {
            RelationshipState state = State();
            if (state == RelationshipState.Self) PrivacyRequested?.Invoke();
            else if (state == RelationshipState.IncomingPending) _ = ActAsync(SocialAction.Decline);
        }

        private void HandleBlock()
        {
            if (_profile != null && !_self) SocialConfirm.Block(_dialog, _text, _profile.DisplayName, () => _ = ActAsync(SocialAction.Block));
        }

        private async Task ActAsync(SocialAction action)
        {
            PublicProfile p = _profile;
            if (p == null || _busyTarget != null) return;
            // people already in the lists are addressed by id, everyone else by the public code
            string target = !string.IsNullOrEmpty(p.MemberId) ? p.MemberId : !string.IsNullOrEmpty(p.FriendCode) ? p.FriendCode : p.Handle;
            SocialSession session = _social.Sessions.Current;
            _busyTarget = target;
            _dirty = true;
            SocialResult r = await _social.Relationships.ActAsync(action, target);
            if (session != _social.Sessions.Current) return;
            _busyTarget = null;
            _dirty = true;
            SocialConfirm.Report(action, r, p.DisplayName, _text, _toast);
            if (!IsOpen || _profile != p) return; // closed or another profile meanwhile
            if (r.Succeeded)
            {
                RelationshipState next = r.Reason == "accepted" ? RelationshipState.Friends : RelationshipRules.After(action);
                p.Relationship = next;
                if (next == RelationshipState.Blocked)
                {
                    Close();
                    return;
                }

                _ = LoadAsync(); // friends may see more (presence, member id) than strangers
            }
        }
    }
}
