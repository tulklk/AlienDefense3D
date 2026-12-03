using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace AlienDefense.Online.Social
{
    public enum DirectoryState
    {
        Idle,

        /// <summary>Waiting for the player to stop typing.</summary>
        Typing,
        Searching,
        Results,
        NoResults,
        Error
    }

    public enum DirectoryQueryKind
    {
        Empty,
        TooShort,
        Invalid,
        FriendCode,
        Handle,
        Name
    }

    /// <summary>Global player search: Friend Code, unique handle ("Name#12345") or name prefix (case- and accent-
    /// insensitive; equal names are told apart by handle). One search at a time: a newer query cancels the older one and
    /// its answer is dropped. Debounced 400 ms, 20 per page, short result cache, server-side limits (30 / min, 600 / day,
    /// at most 10 pages) - it cannot be used to list all players.</summary>
    public sealed class PlayerDirectoryService : IDisposable
    {
        public const int DebounceMilliseconds = 400;
        public const int MinNameLength = 3;
        public const int MaxQueryLength = 40;
        public static readonly TimeSpan ResultCacheTime = TimeSpan.FromSeconds(45);
        private const int MaxCachedSearches = 16;
        private static readonly Regex Code = new Regex("^ALN[2-9A-HJKMNP-TV-Z]{8}$", RegexOptions.CultureInvariant);
        private static readonly Regex Handle = new Regex("^[A-Za-z0-9_.-]{1,50}#[0-9]{3,8}$", RegexOptions.CultureInvariant);

        private sealed class CachedSearch
        {
            public DateTime At;
            public List<PublicProfile> Items;
            public int Next;
        }

        private readonly SocialGateway _gateway;
        private readonly SocialSessionCoordinator _sessions;
        private readonly SocialProfileCache _cache;
        private readonly Dictionary<string, CachedSearch> _recent = new Dictionary<string, CachedSearch>();
        private readonly List<PublicProfile> _results = new List<PublicProfile>();
        private CancellationTokenSource _running;
        private int _nextOffset = -1;

        public PlayerDirectoryService(SocialGateway gateway, SocialSessionCoordinator sessions, SocialProfileCache cache)
        {
            _gateway = gateway;
            _sessions = sessions;
            _cache = cache;
            _sessions.SessionChanged += HandleSession;
        }

        public DirectoryState State { get; private set; } = DirectoryState.Idle;
        public SocialErrorCode Error { get; private set; }
        public string Query { get; private set; } = string.Empty;
        public IReadOnlyList<PublicProfile> Results => _results;
        public bool HasMore => _nextOffset >= 0 && State == DirectoryState.Results;
        public bool IsLoadingMore { get; private set; }

        public event Action Changed;

        /// <summary>Local shape check, before anything is sent. A code typed without its ALN prefix is classified as a name
        /// here; the server still recognises it as a code.</summary>
        public static DirectoryQueryKind Classify(string raw)
        {
            string q = Normalize(raw);
            if (q.Length == 0) return DirectoryQueryKind.Empty;
            if (q.Length > MaxQueryLength || q.IndexOfAny(new[] { '<', '>', '{', '}', '\\' }) >= 0) return DirectoryQueryKind.Invalid;
            for (int i = 0; i < q.Length; i++)
            {
                if (char.IsControl(q[i])) return DirectoryQueryKind.Invalid;
            }

            if (Code.IsMatch(q.ToUpperInvariant().Replace("-", string.Empty).Replace(" ", string.Empty))) return DirectoryQueryKind.FriendCode;
            if (q.IndexOf('#') >= 0) return Handle.IsMatch(q) ? DirectoryQueryKind.Handle : DirectoryQueryKind.Invalid;
            return Fold(q).Length < MinNameLength ? DirectoryQueryKind.TooShort : DirectoryQueryKind.Name;
        }

        /// <summary>Same folding as the server: accents removed, d-stroke = d, lower case, letters / digits / _ only.</summary>
        public static string Fold(string raw)
        {
            string s = (raw ?? string.Empty).Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD).ToLowerInvariant();
            var b = new StringBuilder(s.Length);
            foreach (char c in s)
            {
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_') b.Append(c);
            }

            return b.ToString();
        }

        /// <summary>Call on every keystroke. <paramref name="immediate"/> = the player pressed SEARCH.</summary>
        public async Task SearchAsync(string raw, bool immediate = false)
        {
            Stop();
            Query = Normalize(raw);
            DirectoryQueryKind kind = Classify(raw);
            if (kind == DirectoryQueryKind.Empty)
            {
                Set(DirectoryState.Idle, SocialErrorCode.None, true);
                return;
            }

            if (kind == DirectoryQueryKind.Invalid || kind == DirectoryQueryKind.TooShort)
            {
                // too short while typing is only a hint, not an error, until the player asks for the search
                bool error = immediate || kind == DirectoryQueryKind.Invalid;
                Set(error ? DirectoryState.Error : DirectoryState.Idle, error ? SocialErrorCode.InvalidSearchQuery : SocialErrorCode.None, true);
                return;
            }

            string key = Query.ToLowerInvariant();
            if (_recent.TryGetValue(key, out CachedSearch hit) && _gateway.UtcNow - hit.At < ResultCacheTime)
            {
                _results.Clear();
                _results.AddRange(hit.Items);
                _nextOffset = hit.Next;
                Set(_results.Count > 0 ? DirectoryState.Results : DirectoryState.NoResults, SocialErrorCode.None, false);
                return;
            }

            SocialErrorCode refused = _gateway.Preflight("search");
            if (refused != SocialErrorCode.None)
            {
                Set(DirectoryState.Error, refused, true);
                return;
            }

            CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(_sessions.Current.Token);
            _running = cts;
            try
            {
                if (!immediate)
                {
                    Set(DirectoryState.Typing, SocialErrorCode.None, false);
                    await _gateway.Delay(DebounceMilliseconds, cts.Token);
                }

                if (cts.IsCancellationRequested) return;
                Set(DirectoryState.Searching, SocialErrorCode.None, true);
                SocialResult<SearchDto> r = await _gateway.ReadAsync<SearchDto>("search", new SearchPayload { query = Query, offset = 0 }, cts.Token);
                if (cts.IsCancellationRequested) return;
                if (!r.Succeeded)
                {
                    Set(DirectoryState.Error, r.Error, true);
                    return;
                }

                Append(r.Value);
                Remember(key);
                Set(_results.Count > 0 ? DirectoryState.Results : DirectoryState.NoResults, SocialErrorCode.None, false);
            }
            catch (OperationCanceledException)
            {
                // superseded: the newer search owns the state
            }
        }

        public async Task LoadMoreAsync()
        {
            if (!HasMore || IsLoadingMore) return;
            CancellationTokenSource cts = _running ?? (_running = CancellationTokenSource.CreateLinkedTokenSource(_sessions.Current.Token));
            IsLoadingMore = true;
            Changed?.Invoke();
            SocialResult<SearchDto> r = await _gateway.ReadAsync<SearchDto>("search", new SearchPayload { query = Query, offset = _nextOffset }, cts.Token);
            if (cts.IsCancellationRequested) return; // Stop() already reset IsLoadingMore
            IsLoadingMore = false;
            if (r.Succeeded)
            {
                Error = SocialErrorCode.None;
                Append(r.Value);
                Remember(Query.ToLowerInvariant());
            }
            else
            {
                Error = r.Error; // the results on screen stay
            }

            Changed?.Invoke();
        }

        /// <summary>The screen left the search: a running search is dropped, finished results stay.</summary>
        public void CancelPending()
        {
            bool pending = State == DirectoryState.Typing || State == DirectoryState.Searching;
            Stop();
            if (pending) Set(DirectoryState.Idle, SocialErrorCode.None, true);
        }

        public void Clear()
        {
            Stop();
            Query = string.Empty;
            Set(DirectoryState.Idle, SocialErrorCode.None, true);
        }

        /// <summary>A confirmed action on a search result: the visible copy shows its new state at once.</summary>
        internal void ApplyState(string target, RelationshipState state)
        {
            _recent.Clear();
            bool changed = false;
            foreach (PublicProfile p in _results)
            {
                if (p.FriendCode != target && p.Handle != target) continue;
                p.Relationship = state;
                changed = true;
            }

            if (changed) Changed?.Invoke();
        }

        public void Dispose()
        {
            _sessions.SessionChanged -= HandleSession;
            Stop();
        }

        private void HandleSession(SocialSession session)
        {
            _recent.Clear();
            Clear();
        }

        private void Append(SearchDto page)
        {
            foreach (CardDto c in page.results)
            {
                PublicProfile p = SocialWire.Profile(c, _gateway.UtcNow);
                if (p == null || _results.Exists(x => x.FriendCode == p.FriendCode)) continue;
                _results.Add(p);
            }

            _nextOffset = page.nextOffset;
        }

        private void Remember(string key)
        {
            if (_recent.Count >= MaxCachedSearches) _recent.Clear();
            _recent[key] = new CachedSearch { At = _gateway.UtcNow, Items = new List<PublicProfile>(_results), Next = _nextOffset };
        }

        private void Stop()
        {
            CancellationTokenSource old = _running;
            _running = null;
            IsLoadingMore = false;
            old?.Cancel();
        }

        private void Set(DirectoryState state, SocialErrorCode error, bool clearResults)
        {
            if (clearResults)
            {
                _results.Clear();
                _nextOffset = -1;
            }

            State = state;
            Error = error;
            Changed?.Invoke();
        }

        private static string Normalize(string raw) => (raw ?? string.Empty).Trim().Normalize(NormalizationForm.FormC);
    }
}
