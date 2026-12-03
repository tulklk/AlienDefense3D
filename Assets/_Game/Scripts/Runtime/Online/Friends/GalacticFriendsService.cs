using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using AlienDefense.Online.Authentication;
using AlienDefense.Online.Identity;

namespace AlienDefense.Online.Friends
{
    public enum FriendsState
    {
        /// <summary>Not loaded yet - Friends is loaded only when the player opens it.</summary>
        Idle,
        Loading,
        Ready,
        Offline,
        Failed,

        /// <summary>The Friends service is not enabled for this project / environment.</summary>
        Disabled
    }

    public enum FriendActionStatus
    {
        Done,
        InvalidCode,
        Self,
        AlreadyFriends,
        AlreadyRequested,
        NotFound,
        Blocked,
        RateLimited,
        Offline,
        Busy,
        Failed
    }

    public readonly struct FriendActionResult
    {
        public FriendActionResult(FriendActionStatus status, string message)
        {
            Status = status;
            Message = message;
        }

        public FriendActionStatus Status { get; }
        public string Message { get; }
        public bool Succeeded => Status == FriendActionStatus.Done;
    }

    /// <summary>GALACTIC ALLIANCE - real friends through Unity Gaming Services Friends (app-lifetime, owned by
    /// ApplicationCompositionRoot). Loaded lazily (first open of the Friends screen), never polled.
    ///
    /// Friend code = the commander's public Unity Player Name with its tag ("SoftWavingBongo#53239"): it is what the
    /// Friends service resolves, it never exposes the Player ID, and the tag keeps equal names apart. The account key is
    /// still the Player ID; the code is only an address. Presence is off (nobody sees when you are online). No chat.
    /// Spam guard: 1 request per 3 s, 10 per hour (device-side; the service has its own limits).</summary>
    public sealed class GalacticFriendsService : IDisposable
    {
        public const int MaxRequestsPerHour = 10;

        /// <summary>Outgoing requests waiting for an answer at the same time (spam guard).</summary>
        public const int MaxPendingOutgoing = 20;
        public static readonly TimeSpan MinRequestGap = TimeSpan.FromSeconds(3);
        private static readonly Regex CodePattern = new Regex(@"^[A-Za-z0-9_\-.]{1,50}#[0-9]{4,6}$", RegexOptions.CultureInvariant);

        private readonly IPlayerAuthenticationService _auth;
        private readonly IFriendsBackend _backend;
        private readonly IPlayerDisplayNameService _names;
        private readonly Func<DateTime> _utcNow;
        private readonly Action<string> _log;
        private readonly List<DateTime> _recentRequests = new List<DateTime>();
        private Task _loading;
        private bool _busy;
        private string _loadedFor;
        private string _loadingFor;

        public GalacticFriendsService(IPlayerAuthenticationService auth, IFriendsBackend backend, IPlayerDisplayNameService names,
            Func<DateTime> utcNow = null, Action<string> log = null)
        {
            _auth = auth;
            _backend = backend;
            _names = names;
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
            _log = log;
            if (_backend != null) _backend.Changed += Raise;
            if (_auth != null) _auth.PlayerIdChanged += HandlePlayerIdChanged;
        }

        public FriendsState State { get; private set; } = FriendsState.Idle;
        public bool IsBusy => _busy;

        /// <summary>Player ID the current lists were loaded for; null before the first load / after an account change.</summary>
        public string LoadedFor => _loadedFor;
        public IReadOnlyList<FriendEntry> Friends => _backend != null ? _backend.Friends : Array.Empty<FriendEntry>();
        public IReadOnlyList<FriendEntry> IncomingRequests => _backend != null ? _backend.IncomingRequests : Array.Empty<FriendEntry>();
        public IReadOnlyList<FriendEntry> OutgoingRequests => _backend != null ? _backend.OutgoingRequests : Array.Empty<FriendEntry>();
        public IReadOnlyList<FriendEntry> Blocked => _backend != null ? _backend.Blocked : Array.Empty<FriendEntry>();

        /// <summary>This commander's friend code to share; null until the online name is known.</summary>
        public string MyFriendCode => _names != null && !string.IsNullOrEmpty(_names.OnlineFullName) && !string.IsNullOrEmpty(_names.NameTag)
            ? _names.OnlineFullName
            : null;

        /// <summary>Main thread; lists or state changed.</summary>
        public event Action Changed;

        /// <summary>Loads the lists once per signed-in player (call when the Friends screen opens).</summary>
        public Task EnsureLoadedAsync()
        {
            if (_backend == null)
            {
                SetState(FriendsState.Disabled);
                return Task.CompletedTask;
            }

            if (_auth == null || !_auth.IsAuthorized)
            {
                SetState(FriendsState.Offline);
                return Task.CompletedTask;
            }

            if (State == FriendsState.Ready && _loadedFor == _auth.PlayerId) return Task.CompletedTask;
            if (_loading != null && !_loading.IsCompleted && _loadingFor == _auth.PlayerId) return _loading;
            _loadingFor = _auth.PlayerId;
            _loading = LoadAsync(_auth.PlayerId);
            return _loading;
        }

        /// <summary>Pull-to-refresh / manual refresh. One request at a time.</summary>
        public async Task<FriendActionResult> RefreshAsync()
        {
            if (State != FriendsState.Ready) {
                await EnsureLoadedAsync();
                return State == FriendsState.Ready ? new FriendActionResult(FriendActionStatus.Done, null) : Offline();
            }

            return await Act(() => _backend.RefreshAsync(), "Alliance list updated.");
        }

        public static bool IsValidCode(string code) => !string.IsNullOrEmpty(code) && CodePattern.IsMatch(code.Trim());

        public async Task<FriendActionResult> SendRequestAsync(string rawCode)
        {
            string code = rawCode == null ? string.Empty : rawCode.Trim();
            if (!IsValidCode(code)) return new FriendActionResult(FriendActionStatus.InvalidCode, "Enter a friend code like Name#12345.");
            string mine = MyFriendCode;
            if (mine != null && string.Equals(mine, code, StringComparison.OrdinalIgnoreCase))
            {
                return new FriendActionResult(FriendActionStatus.Self, "That is your own friend code.");
            }

            foreach (FriendEntry f in Friends)
            {
                if (string.Equals(f.FullName, code, StringComparison.OrdinalIgnoreCase)) return new FriendActionResult(FriendActionStatus.AlreadyFriends, "Already in your alliance.");
            }

            foreach (FriendEntry f in OutgoingRequests)
            {
                if (string.Equals(f.FullName, code, StringComparison.OrdinalIgnoreCase)) return new FriendActionResult(FriendActionStatus.AlreadyRequested, "Request already sent.");
            }

            if (OutgoingRequests.Count >= MaxPendingOutgoing)
            {
                return new FriendActionResult(FriendActionStatus.RateLimited, "Too many requests are waiting for an answer. Cancel some first.");
            }

            string limit = CheckRequestLimit();
            if (limit != null) return new FriendActionResult(FriendActionStatus.RateLimited, limit);
            FriendActionResult result = await Act(() => _backend.SendRequestByNameAsync(code), "Request sent to " + CommanderNamePolicy.BaseName(code) + ".");
            if (result.Status == FriendActionStatus.Done) _recentRequests.Add(_utcNow());
            return result;
        }

        public Task<FriendActionResult> AcceptAsync(string memberId) => ActOn(memberId, id => _backend.AcceptAsync(id), "New ally joined your alliance.");
        public Task<FriendActionResult> DeclineAsync(string memberId) => ActOn(memberId, id => _backend.DeclineAsync(id), "Request declined.");
        public Task<FriendActionResult> CancelAsync(string memberId) => ActOn(memberId, id => _backend.CancelOutgoingAsync(id), "Request cancelled.");
        public Task<FriendActionResult> RemoveAsync(string memberId) => ActOn(memberId, id => _backend.RemoveFriendAsync(id), "Removed from your alliance.");
        public Task<FriendActionResult> BlockAsync(string memberId) => ActOn(memberId, id => _backend.BlockAsync(id), "Player blocked.");
        public Task<FriendActionResult> UnblockAsync(string memberId) => ActOn(memberId, id => _backend.UnblockAsync(id), "Player unblocked.");

        /// <summary>Member ids of the current friends (for the Friends ranking). Never includes blocked players.</summary>
        public List<string> FriendIds()
        {
            var ids = new List<string>(Friends.Count);
            foreach (FriendEntry f in Friends) ids.Add(f.MemberId);
            return ids;
        }

        public void Dispose()
        {
            if (_backend != null) _backend.Changed -= Raise;
            if (_auth != null) _auth.PlayerIdChanged -= HandlePlayerIdChanged;
        }

        // ------------------------------------------------------------------ internals

        private async Task LoadAsync(string playerId)
        {
            SetState(FriendsState.Loading);
            try
            {
                await _backend.InitializeAsync();
                if (_auth.PlayerId != playerId) return; // account changed meanwhile: the next open reloads
                _loadedFor = playerId;
                SetState(FriendsState.Ready);
            }
            catch (FriendsBackendException e)
            {
                if (_auth.PlayerId != playerId) return; // a failure of the previous account says nothing about this one
                SetState(e.Kind == FriendsErrorKind.ServiceDisabled ? FriendsState.Disabled
                    : e.Kind == FriendsErrorKind.Network || e.Kind == FriendsErrorKind.NotSignedIn ? FriendsState.Offline
                    : FriendsState.Failed);
                _log?.Invoke("[Friends] load failed: " + e.Kind);
            }
            catch (Exception e)
            {
                if (_auth.PlayerId != playerId) return;
                SetState(FriendsState.Failed);
                _log?.Invoke("[Friends] load failed: " + e.GetType().Name);
            }
        }

        private Task<FriendActionResult> ActOn(string memberId, Func<string, Task> call, string success)
        {
            if (string.IsNullOrEmpty(memberId)) return Task.FromResult(new FriendActionResult(FriendActionStatus.NotFound, "Player not found."));
            return Act(() => call(memberId), success);
        }

        private async Task<FriendActionResult> Act(Func<Task> call, string success)
        {
            if (State != FriendsState.Ready || _auth == null || !_auth.IsAuthorized) return Offline();
            if (_busy) return new FriendActionResult(FriendActionStatus.Busy, "Please wait - the last action is still running.");
            _busy = true;
            string account = _auth.PlayerId;
            Raise();
            try
            {
                await call();
                if (_auth.PlayerId != account)
                {
                    // The account changed while the request ran: its outcome belongs to the previous account.
                    return new FriendActionResult(FriendActionStatus.Failed, "Your account changed - the alliance was reloaded.");
                }

                return new FriendActionResult(FriendActionStatus.Done, success);
            }
            catch (FriendsBackendException e)
            {
                switch (e.Kind)
                {
                    case FriendsErrorKind.NotFound: return new FriendActionResult(FriendActionStatus.NotFound, "No commander with that code.");
                    case FriendsErrorKind.AlreadyExists: return new FriendActionResult(FriendActionStatus.AlreadyRequested, "Already connected or requested.");
                    case FriendsErrorKind.TargetingSelf: return new FriendActionResult(FriendActionStatus.Self, "That is your own friend code.");
                    case FriendsErrorKind.Blocked: return new FriendActionResult(FriendActionStatus.Blocked, "This action is not possible with a blocked player.");
                    case FriendsErrorKind.RateLimited: return new FriendActionResult(FriendActionStatus.RateLimited, "Too many requests - try again later.");
                    case FriendsErrorKind.Network:
                    case FriendsErrorKind.NotSignedIn: return Offline();
                    default: return new FriendActionResult(FriendActionStatus.Failed, "The Galactic Alliance service did not answer. Try again later.");
                }
            }
            catch (Exception)
            {
                return new FriendActionResult(FriendActionStatus.Failed, "The Galactic Alliance service did not answer. Try again later.");
            }
            finally
            {
                _busy = false;
                Raise();
            }
        }

        private string CheckRequestLimit()
        {
            DateTime now = _utcNow();
            _recentRequests.RemoveAll(t => now - t > TimeSpan.FromHours(1));
            if (_recentRequests.Count > 0 && now - _recentRequests[_recentRequests.Count - 1] < MinRequestGap) return "Slow down - wait a few seconds.";
            return _recentRequests.Count >= MaxRequestsPerHour ? "You sent " + MaxRequestsPerHour + " requests this hour. Try again later." : null;
        }

        private static FriendActionResult Offline() =>
            new FriendActionResult(FriendActionStatus.Offline, "Connect to the Galactic network to manage your alliance.");

        private void HandlePlayerIdChanged(string playerId)
        {
            _loadedFor = null;
            _recentRequests.Clear();
            (_backend as IAccountScopedFriendsBackend)?.ResetForAccount(); // the previous account's lists are gone at once
            SetState(FriendsState.Idle);
        }

        private void SetState(FriendsState state)
        {
            State = state;
            Raise();
        }

        private void Raise() => Changed?.Invoke();
    }
}
