using System;
using System.Collections.Generic;
using AlienDefense.Online.Friends;
using AlienDefense.Online.Identity;
using UnityEngine;

namespace AlienDefense.UI.Leaderboard
{
    /// <summary>Drives the GALACTIC ALLIANCE popup from GalacticFriendsService (plain class, created by
    /// LeaderboardPresenter). Loads the alliance only when opened; every destructive action (remove / block) asks first.
    /// Names are shown through CommanderNamePolicy (unsafe names -> Commander-XXXX); raw player ids are never shown.</summary>
    public sealed class GalacticAlliancePresenter
    {
        private static readonly Color Info = new Color(0.72f, 0.84f, 0.91f, 1f);
        private static readonly Color Good = new Color(0.45f, 1f, 0.55f, 1f);
        private static readonly Color Bad = new Color(1f, 0.55f, 0.5f, 1f);

        private readonly GalacticAlliancePanelView _view;
        private readonly GalacticFriendsService _friends;
        private readonly Func<string, string, string> _t;
        private readonly List<AllianceRowModel> _rows = new List<AllianceRowModel>();
        private bool _open;

        /// <summary>Fired when the popup closes (the Friends ranking reloads so new allies appear).</summary>
        public event Action Closed;

        public GalacticAlliancePresenter(GalacticAlliancePanelView view, GalacticFriendsService friends, Func<string, string, string> localize)
        {
            _view = view;
            _friends = friends;
            _t = localize ?? ((key, fallback) => fallback);
            _view.CloseClicked += Close;
            _view.CopyClicked += HandleCopy;
            _view.SendClicked += HandleSend;
            _view.RefreshClicked += HandleRefresh;
        }

        public bool IsOpen => _open;

        public async void Open()
        {
            if (_view == null || _friends == null) return;
            _open = true;
            _view.Show();
            _friends.Changed += Render;
            Render();
            await _friends.EnsureLoadedAsync();
            if (_open) Render();
        }

        public void Close()
        {
            if (!_open) return;
            _open = false;
            _friends.Changed -= Render;
            _view.Hide();
            Closed?.Invoke();
        }

        public bool TryHandleBack() => _open && _view.TryHandleBack();

        public void Dispose()
        {
            if (_open) _friends.Changed -= Render;
            _view.CloseClicked -= Close;
            _view.CopyClicked -= HandleCopy;
            _view.SendClicked -= HandleSend;
            _view.RefreshClicked -= HandleRefresh;
        }

        private void Render()
        {
            if (!_open || _view == null) return;
            string code = _friends.MyFriendCode;
            _view.SetCode(code ?? _t("alliance.code.none", "Connect once to get your friend code"));
            _view.SetBusy(_friends.IsBusy || _friends.State == FriendsState.Loading);

            _rows.Clear();
            switch (_friends.State)
            {
                case FriendsState.Loading:
                case FriendsState.Idle:
                    _view.SetStatus(_t("alliance.status.loading", "Scanning the Galactic Alliance..."), Info);
                    break;
                case FriendsState.Offline:
                    _view.SetStatus(_t("alliance.status.offline", "Offline - connect to manage your alliance."), Bad);
                    break;
                case FriendsState.Disabled:
                    _view.SetStatus(_t("alliance.status.disabled", "The Galactic Alliance is not available in this build."), Bad);
                    break;
                case FriendsState.Failed:
                    _view.SetStatus(_t("alliance.status.failed", "The alliance service did not answer. Tap REFRESH to retry."), Bad);
                    break;
            }

            if (_friends.State == FriendsState.Ready)
            {
                Section(_t("alliance.section.incoming", "INCOMING REQUESTS"), _friends.IncomingRequests, e => new AllianceRowModel(Name(e), _t("alliance.row.wants", "Wants to join your alliance"),
                    false, _t("alliance.accept", "ACCEPT"), () => Act(_friends.AcceptAsync(e.MemberId)),
                    _t("alliance.decline", "DECLINE"), () => Act(_friends.DeclineAsync(e.MemberId))));
                Section(_t("alliance.section.allies", "ALLIES"), _friends.Friends, e => new AllianceRowModel(Name(e), _t("alliance.row.ally", "Alliance member"),
                    false, _t("alliance.remove", "REMOVE"), () => _view.Confirm(string.Format(_t("alliance.confirm.remove", "Remove {0} from your alliance?"), Name(e)), () => Act(_friends.RemoveAsync(e.MemberId))),
                    _t("alliance.block", "BLOCK"), () => _view.Confirm(string.Format(_t("alliance.confirm.block", "Block {0}? They can no longer send you requests."), Name(e)), () => Act(_friends.BlockAsync(e.MemberId)))));
                Section(_t("alliance.section.sent", "SENT REQUESTS"), _friends.OutgoingRequests, e => new AllianceRowModel(Name(e), _t("alliance.row.pending", "Waiting for an answer"),
                    false, _t("alliance.cancel", "CANCEL"), () => Act(_friends.CancelAsync(e.MemberId))));
                Section(_t("alliance.section.blocked", "BLOCKED"), _friends.Blocked, e => new AllianceRowModel(Name(e), null,
                    false, _t("alliance.unblock", "UNBLOCK"), () => Act(_friends.UnblockAsync(e.MemberId))));
                _view.SetEmpty(_rows.Count == 0
                    ? _t("alliance.empty", "No allies yet. Share your friend code or enter a commander's code above.")
                    : null);
            }
            else
            {
                _view.SetEmpty(null);
            }

            _view.SetRows(_rows);
        }

        private void Section(string title, IReadOnlyList<FriendEntry> list, Func<FriendEntry, AllianceRowModel> row)
        {
            if (list == null || list.Count == 0) return;
            _rows.Add(new AllianceRowModel(title + "  (" + list.Count + ")", null, true));
            for (int i = 0; i < list.Count; i++) _rows.Add(row(list[i]));
        }

        private static string Name(FriendEntry e) => CommanderNamePolicy.SafeDisplayName(e.FullName, e.MemberId);

        private async void Act(System.Threading.Tasks.Task<FriendActionResult> task)
        {
            FriendActionResult r = await task;
            if (!_open) return;
            _view.SetStatus(r.Message, r.Succeeded ? Good : Bad);
            Render();
        }

        private async void HandleSend(string raw)
        {
            FriendActionResult r = await _friends.SendRequestAsync(raw);
            if (!_open) return;
            if (r.Succeeded) _view.ClearInput();
            _view.SetStatus(r.Message, r.Succeeded ? Good : Bad);
            Render();
        }

        private async void HandleRefresh()
        {
            FriendActionResult r = await _friends.RefreshAsync();
            if (!_open) return;
            _view.SetStatus(r.Succeeded ? _t("alliance.status.refreshed", "Alliance list updated.") : r.Message, r.Succeeded ? Good : Bad);
            Render();
        }

        private void HandleCopy()
        {
            string code = _friends.MyFriendCode;
            if (string.IsNullOrEmpty(code)) return;
            GUIUtility.systemCopyBuffer = code;
            _view.SetStatus(_t("alliance.copied", "Friend code copied - share it with your allies."), Good);
        }
    }
}
