using System;
using System.Threading.Tasks;
using AlienDefense.Online.Authentication;
using AlienDefense.Save;

namespace AlienDefense.Online.Identity
{
    public enum NameSyncState
    {
        /// <summary>Not signed in yet and nothing cached: the local profile name is shown.</summary>
        LocalOnly,
        Loading,

        /// <summary>The name was read from the server during this session.</summary>
        Online,

        /// <summary>Offline / failed, showing the name cached for this Player ID on this device.</summary>
        Cached,
        Failed
    }

    public enum NameChangeStatus
    {
        Changed,
        Unchanged,
        Invalid,
        Offline,
        RateLimited,
        Busy,
        Failed
    }

    public readonly struct NameChangeResult
    {
        public NameChangeResult(NameChangeStatus status, string message, CommanderNameIssue issue = CommanderNameIssue.None)
        {
            Status = status;
            Message = message;
            Issue = issue;
        }

        public NameChangeStatus Status { get; }
        public string Message { get; }
        public CommanderNameIssue Issue { get; }
        public bool Succeeded => Status == NameChangeStatus.Changed || Status == NameChangeStatus.Unchanged;
    }

    public interface IPlayerDisplayNameService
    {
        /// <summary>The name every screen shows for the local player (base name, no tag).</summary>
        string CommanderName { get; }

        /// <summary>"Name#1234" as stored online, or null when never read.</summary>
        string OnlineFullName { get; }

        /// <summary>"1234" - shown small next to the name so two equal names can be told apart.</summary>
        string NameTag { get; }

        NameSyncState SyncState { get; }
        bool IsRenaming { get; }

        /// <summary>The player typed a custom name on this device before it was linked to the online name.</summary>
        bool HasUnpublishedLocalName { get; }

        /// <summary>Main thread; fired whenever CommanderName / tag / state changes.</summary>
        event Action NameChanged;

        /// <summary>Reads the online name again (Account Center open, manual retry). Never loops on its own.</summary>
        Task RefreshAsync();

        Task<NameChangeResult> RenameAsync(string rawName);

        /// <summary>Synchronous rule check for live input feedback.</summary>
        CommanderNameIssue Validate(string rawName, out string normalized);
    }

    /// <summary>One commander name for the whole game (Account Center, Profile, Galactic Rankings, later Friends).
    ///
    /// Source of truth = Unity Authentication Player Names ("SoftWavingBongo#53239"), read once per sign-in and
    /// cached per Player ID. The local profile name is a mirror: it adopts the online name automatically only while the
    /// player never chose one ("UFO_Pilot_..." default); a name the player typed on this device is never overwritten -
    /// it is reported through HasUnpublishedLocalName so the UI can offer to publish it. The account's online name is
    /// changed ONLY by an explicit RenameAsync call (player action). App-lifetime, owned by ApplicationCompositionRoot.
    /// No polling: reads happen on sign-in / Player ID change / explicit refresh.</summary>
    public sealed class PlayerDisplayNameService : IPlayerDisplayNameService, IDisposable
    {
        public const int MaxRenamesPerDay = 3;
        public static readonly TimeSpan MinRenameGap = TimeSpan.FromSeconds(60);
        private const string DefaultLocalPrefix = "UFO_Pilot_";

        private readonly IPlayerAuthenticationService _auth;
        private readonly IPlayerNameBackend _backend;
        private readonly PlayerProfileService _profile;
        private readonly IPlayerNameCache _cache;
        private readonly Func<DateTime> _utcNow;
        private readonly Action<string> _log;

        private string _playerId;
        private string _fetchedFor;
        private Task _fetch;
        private bool _renaming;
        private bool _disposed;

        private readonly IProviderIdentityEvents _identityEvents;
        private readonly Random _random;

        public PlayerDisplayNameService(IPlayerAuthenticationService auth, IPlayerNameBackend backend, PlayerProfileService profile,
            IPlayerNameCache cache, Func<DateTime> utcNow = null, Action<string> log = null, IProviderIdentityEvents identityEvents = null,
            Random random = null)
        {
            _identityEvents = identityEvents;
            _random = random ?? new Random();
            if (_identityEvents != null) _identityEvents.ProviderIdentityConfirmed += HandleProviderIdentity;
            if (profile != null) profile.ProfileReplaced += HandleProfileReplaced;
            _auth = auth;
            _backend = backend;
            _profile = profile;
            _cache = cache;
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
            _log = log;
            SyncState = NameSyncState.LocalOnly;

            if (_auth != null)
            {
                _auth.StateChanged += HandleAuthStateChanged;
                _auth.PlayerIdChanged += HandlePlayerIdChanged;
                AdoptPlayer(_auth.PlayerId);
                if (_auth.IsAuthorized) _ = RefreshAsync();
            }
        }

        public string OnlineFullName { get; private set; }
        public NameSyncState SyncState { get; private set; }
        public bool IsRenaming => _renaming;
        public event Action NameChanged;

        public string CommanderName
        {
            get
            {
                // Private name first when the account chose it (Google / typed / guest random) - shown on the player's
                // own screens immediately, even before (or without) publishing it online.
                if (_profile != null && IsChosenPrivateName(_profile.NameSource) && !string.IsNullOrEmpty(_profile.DisplayName))
                    return _profile.DisplayName;
                if (!string.IsNullOrEmpty(OnlineFullName) && !HasUnpublishedLocalName)
                {
                    return CommanderNamePolicy.SafeDisplayName(OnlineFullName, _playerId);
                }

                string local = _profile != null ? _profile.DisplayName : null;
                return string.IsNullOrEmpty(local) ? AlienDefense.Online.Leaderboards.CommanderAlias.For(_playerId) : local;
            }
        }

        public string NameTag => HasUnpublishedLocalName ? string.Empty : CommanderNamePolicy.NameTag(OnlineFullName);

        public bool HasUnpublishedLocalName
        {
            get
            {
                if (string.IsNullOrEmpty(OnlineFullName) || _profile == null) return false;
                string local = _profile.DisplayName;
                return !IsDefaultLocalName(local)
                       && !string.Equals(local, CommanderNamePolicy.BaseName(OnlineFullName), StringComparison.Ordinal);
            }
        }

        public CommanderNameIssue Validate(string rawName, out string normalized) => CommanderNamePolicy.Validate(rawName, out normalized);

        public Task RefreshAsync()
        {
            if (_disposed || _auth == null || !_auth.IsAuthorized || _backend == null) return Task.CompletedTask;
            if (_fetch != null && !_fetch.IsCompleted) return _fetch;
            _fetch = FetchAsync(_auth.PlayerId);
            return _fetch;
        }

        public async Task<NameChangeResult> RenameAsync(string rawName)
        {
            CommanderNameIssue issue = CommanderNamePolicy.Validate(rawName, out string name);
            if (issue != CommanderNameIssue.None) return new NameChangeResult(NameChangeStatus.Invalid, CommanderNamePolicy.Describe(issue), issue);
            if (_renaming) return new NameChangeResult(NameChangeStatus.Busy, "A name change is already in progress.");
            if (_auth == null || !_auth.IsAuthorized || _backend == null)
            {
                return new NameChangeResult(NameChangeStatus.Offline, "Connect to the Galactic network to change your commander name.");
            }

            string playerId = _auth.PlayerId;
            if (!string.IsNullOrEmpty(OnlineFullName) && !HasUnpublishedLocalName
                && string.Equals(CommanderNamePolicy.BaseName(OnlineFullName), name, StringComparison.Ordinal))
            {
                return new NameChangeResult(NameChangeStatus.Unchanged, "That is already your commander name.");
            }

            string limit = CheckRateLimit(playerId);
            if (limit != null) return new NameChangeResult(NameChangeStatus.RateLimited, limit);

            _renaming = true;
            Raise();
            try
            {
                string full = await _backend.UpdateNameAsync(name);
                if (_disposed) return new NameChangeResult(NameChangeStatus.Failed, "Cancelled.");
                if (_auth.PlayerId != playerId)
                {
                    // The account changed while the request was in flight: never show or cache it for the new one.
                    return new NameChangeResult(NameChangeStatus.Failed, "Your account changed during the update. Try again.");
                }

                RecordRename(playerId);
                ApplyOnlineName(playerId, string.IsNullOrEmpty(full) ? name : full, publishedByPlayer: true);
                SyncState = NameSyncState.Online;
                _log?.Invoke("[CommanderName] renamed");
                return new NameChangeResult(NameChangeStatus.Changed, "Commander name updated.");
            }
            catch (PlayerNameException e)
            {
                return new NameChangeResult(e.Kind == PlayerNameErrorKind.RateLimited ? NameChangeStatus.RateLimited
                    : e.Kind == PlayerNameErrorKind.InvalidName ? NameChangeStatus.Invalid
                    : e.Kind == PlayerNameErrorKind.Network || e.Kind == PlayerNameErrorKind.NotSignedIn ? NameChangeStatus.Offline
                    : NameChangeStatus.Failed, Explain(e.Kind));
            }
            catch (Exception)
            {
                return new NameChangeResult(NameChangeStatus.Failed, Explain(PlayerNameErrorKind.Unknown));
            }
            finally
            {
                _renaming = false;
                Raise();
            }
        }

        public void Dispose()
        {
            _disposed = true;
            if (_identityEvents != null) _identityEvents.ProviderIdentityConfirmed -= HandleProviderIdentity;
            if (_profile != null) _profile.ProfileReplaced -= HandleProfileReplaced;
            if (_auth != null)
            {
                _auth.StateChanged -= HandleAuthStateChanged;
                _auth.PlayerIdChanged -= HandlePlayerIdChanged;
            }
        }

        // ------------------------------------------------------------------ internals

        private async Task FetchAsync(string playerId)
        {
            SyncState = NameSyncState.Loading;
            Raise();
            try
            {
                string full = await _backend.GetNameAsync();
                if (_disposed || _auth.PlayerId != playerId) return; // stale answer for a previous account
                _fetchedFor = playerId;
                ApplyOnlineName(playerId, full, publishedByPlayer: false);
                SyncState = NameSyncState.Online;
            }
            catch (Exception e)
            {
                if (_disposed || _auth.PlayerId != playerId) return;
                SyncState = string.IsNullOrEmpty(OnlineFullName) ? NameSyncState.Failed : NameSyncState.Cached;
                _log?.Invoke("[CommanderName] read failed: " + (e is PlayerNameException p ? p.Kind.ToString() : e.GetType().Name));
            }

            Raise();
        }

        private void ApplyOnlineName(string playerId, string fullName, bool publishedByPlayer)
        {
            if (string.IsNullOrEmpty(fullName)) return;
            OnlineFullName = fullName;
            _cache?.Save(playerId, fullName);

            // Mirror into the local profile only when the player asked for this name, or never chose one.
            string baseName = CommanderNamePolicy.BaseName(fullName);
            if (_profile != null && _profile.NameSource == CommanderNameSource.Google
                && string.Equals(baseName, CommanderNameText.PublicCandidate(_profile.GoogleDisplayName), StringComparison.Ordinal))
            {
                // the public form of the Google name was published: the private (accented, spaced) Google name stays
                Raise();
                return;
            }

            if (_profile != null && IsChosenPrivateName(_profile.NameSource)
                && string.Equals(baseName, CommanderNameText.PublicCandidate(_profile.DisplayName), StringComparison.Ordinal))
            {
                // the public form of the player's own private name ("Trần Nova" -> "TranNova"): the private name stays
                Raise();
                return;
            }

            if (_profile != null && !publishedByPlayer && IsChosenPrivateName(_profile.NameSource))
            {
                Raise(); // an online read never replaces a name this account chose (Google / typed / guest)
                return;
            }

            if (_profile != null && (publishedByPlayer || IsDefaultLocalName(_profile.DisplayName))
                && !string.Equals(_profile.DisplayName, baseName, StringComparison.Ordinal))
            {
                if (_profile.TrySetDisplayName(baseName, out _, publishedByPlayer ? CommanderNameSource.Custom : CommanderNameSource.OnlineName)) _cache?.SaveMirroredLocalName(baseName);
            }
            else if (_profile != null && publishedByPlayer)
            {
                _cache?.SaveMirroredLocalName(baseName);
            }

            Raise();
        }

        private void AdoptPlayer(string playerId)
        {
            if (playerId == _playerId) return;
            _playerId = playerId;
            _fetchedFor = null;
            OnlineFullName = _cache?.Load(playerId); // this account's last known name, never another account's
            SyncState = string.IsNullOrEmpty(OnlineFullName) ? NameSyncState.LocalOnly : NameSyncState.Cached;
            Raise();
        }

        private void HandlePlayerIdChanged(string playerId)
        {
            AdoptPlayer(playerId);
            if (_auth.IsAuthorized) _ = RefreshAsync();
        }

        private void HandleAuthStateChanged(PlayerAuthState state)
        {
            AdoptPlayer(_auth.PlayerId);
            if (_auth.IsAuthorized && _fetchedFor != _auth.PlayerId) _ = RefreshAsync();
        }

        private string CheckRateLimit(string playerId)
        {
            long[] history = _cache != null ? _cache.LoadRenameHistory(playerId) : Array.Empty<long>();
            DateTime now = _utcNow();
            int inLastDay = 0;
            DateTime last = DateTime.MinValue;
            for (int i = 0; i < history.Length; i++)
            {
                var at = new DateTime(history[i], DateTimeKind.Utc);
                if (now - at < TimeSpan.FromDays(1)) inLastDay++;
                if (at > last) last = at;
            }

            if (last != DateTime.MinValue && now - last < MinRenameGap) return "Please wait a minute before renaming again.";
            if (inLastDay >= MaxRenamesPerDay) return "You can rename " + MaxRenamesPerDay + " times per day. Try again tomorrow.";
            return null;
        }

        private void RecordRename(string playerId)
        {
            if (_cache == null) return;
            long[] history = _cache.LoadRenameHistory(playerId);
            long now = _utcNow().Ticks;
            int keep = Math.Min(history.Length, MaxRenamesPerDay - 1);
            var next = new long[keep + 1];
            Array.Copy(history, history.Length - keep, next, 0, keep);
            next[keep] = now;
            _cache.SaveRenameHistory(playerId, next);
        }

        /// <summary>True when the player never typed the local name: the "UFO_Pilot_..." default, or a name this service
        /// mirrored from an online name earlier (possibly of another account on this device).</summary>
        private bool IsDefaultLocalName(string local)
        {
            if (string.IsNullOrEmpty(local) || local.StartsWith(DefaultLocalPrefix, StringComparison.Ordinal)) return true;
            string mirrored = _cache?.LoadMirroredLocalName();
            return !string.IsNullOrEmpty(mirrored) && string.Equals(local, mirrored, StringComparison.Ordinal);
        }

        private static string Explain(PlayerNameErrorKind kind)
        {
            switch (kind)
            {
                case PlayerNameErrorKind.Network: return "No connection - your name was not changed. Try again when online.";
                case PlayerNameErrorKind.NotSignedIn: return "Your session is not connected. Reconnect in Account Center, then try again.";
                case PlayerNameErrorKind.InvalidName: return "The server refused that name. Try another one.";
                case PlayerNameErrorKind.RateLimited: return "Too many name changes. Try again later.";
                case PlayerNameErrorKind.ServiceUnavailable: return "The name service is temporarily unavailable. Try again later.";
                default: return "The name could not be changed. Try again later.";
            }
        }

        private void Raise() => NameChanged?.Invoke();

        // ------------------------------------------------------------------ GALACTIC IDENTITY 10: name sources

        private static bool IsChosenPrivateName(CommanderNameSource source) =>
            source == CommanderNameSource.Google || source == CommanderNameSource.Custom || source == CommanderNameSource.GuestRandom;

        /// <summary>The name other players see (Unity Player Name base) - never the private Google name unless the player
        /// agreed to publish it.</summary>
        public string PublicCommanderName
        {
            get
            {
                if (!string.IsNullOrEmpty(OnlineFullName)) return CommanderNamePolicy.SafeDisplayName(OnlineFullName, _playerId);
                // not read yet: never present a private Google name as the public one
                bool privateGoogle = _profile != null && _profile.NameSource == CommanderNameSource.Google && _profile.PublicNameConsent != PublicNameConsent.UseGoogleName;
                return privateGoogle ? AlienDefense.Online.Leaderboards.CommanderAlias.For(_playerId) : CommanderName;
            }
        }

        /// <summary>The Google name is shown privately but the player has not answered "Use this name publicly?" yet.</summary>
        public bool NeedsPublicNameDecision =>
            _profile != null && _profile.NameSource == CommanderNameSource.Google && !string.IsNullOrEmpty(_profile.GoogleDisplayName)
            && _profile.PublicNameConsent == PublicNameConsent.NotAsked;

        /// <summary>Public suggestion for the Google name ("Phan Thanh Tú" -> "PhanThanhTu"), null when unusable.</summary>
        public string GooglePublicCandidate => _profile != null ? CommanderNameText.PublicCandidate(_profile.GoogleDisplayName) : null;

        private void HandleProfileReplaced()
        {
            // another account's save is now loaded: its own name sources apply, nothing of the previous one
            AdoptPlayer(_auth != null ? _auth.PlayerId : null);
            Raise();
        }

        /// <summary>Unity Authentication confirmed a Google link / sign-in / profile refresh for the active Player ID.</summary>
        private void HandleProviderIdentity(ProviderIdentity identity)
        {
            if (_disposed || _profile == null || identity.ProviderKey != AuthProviderKeys.Google) return;
            ApplyGoogleName(identity.PlayerId, identity.DisplayName, explicitRequest: identity.Kind == ProviderIdentityKind.Refreshed);
        }

        /// <summary>Applies a verified Google display name to THIS account's save. Never for another Player ID, never
        /// over a typed name unless the player explicitly asked ("Use Google Name"). A bad / missing name keeps the
        /// current one - name problems never turn a successful sign-in into a failure.</summary>
        public bool ApplyGoogleName(string playerId, string rawGoogleName, bool explicitRequest)
        {
            if (_profile == null || string.IsNullOrEmpty(playerId)) return false;
            if (_auth != null && _auth.PlayerId != playerId) return false;                         // stale callback
            string owner = _profile.OwnerPlayerId;
            if (!string.IsNullOrEmpty(owner) && owner != playerId) return false;                  // not this account's save
            if (!CommanderNameText.TryNormalizePrivate(rawGoogleName, out string name, out _))
            {
                _log?.Invoke("[CommanderName] Google profile name missing or unusable - current name kept.");
                return false;
            }

            _profile.SetGoogleDisplayName(name, _utcNow());
            CommanderNameSource source = _profile.NameSource;
            bool typed = source == CommanderNameSource.Custom
                         || (source == CommanderNameSource.LegacyDefault && !IsDefaultLocalName(_profile.DisplayName));
            if (typed && !explicitRequest)
            {
                _log?.Invoke("[CommanderName] Google name stored; the player's own name stays (custom names win).");
                Raise();
                return false;
            }

            _profile.SetCommanderName(name, CommanderNameSource.Google);
            _log?.Invoke("[CommanderName] Google name applied to this Commander's profile.");
            Raise();
            return true;
        }

        /// <summary>"Use Google Name" with the name already stored for this account (no new credential needed).</summary>
        public bool UseStoredGoogleName() =>
            _profile != null && !string.IsNullOrEmpty(_profile.GoogleDisplayName) && ApplyGoogleName(_auth != null ? _auth.PlayerId : _profile.OwnerPlayerId, _profile.GoogleDisplayName, true);

        /// <summary>Private name typed by the player (Unicode allowed); it always wins over the Google name.</summary>
        public bool SetCustomPrivateName(string raw, out string error)
        {
            error = null;
            if (_profile == null) return false;
            if (!CommanderNameText.TryNormalizePrivate(raw, out string name, out error)) return false;
            _profile.SetCommanderName(name, CommanderNameSource.Custom);
            Raise();
            return true;
        }

        /// <summary>A fresh random guest name for the Edit Name field ("Randomize"); nothing is saved until Save.</summary>
        public string GenerateGuestName() =>
            GuestNameGenerator.Generate(_random, _profile != null ? _profile.GoogleDisplayName : null, _profile != null ? _profile.DisplayName : null);

        /// <summary>Save a name produced by GenerateGuestName: it keeps the GuestRandom source, so a later Google link may
        /// still replace it (a typed name would win over Google).</summary>
        public bool SetGeneratedGuestName(string raw, out string error)
        {
            error = null;
            if (_profile == null) return false;
            if (!CommanderNameText.TryNormalizePrivate(raw, out string name, out error)) return false;
            _profile.SetCommanderName(name, CommanderNameSource.GuestRandom);
            Raise();
            return true;
        }

        /// <summary>True when a public name change can be sent now (signed in, name backend present).</summary>
        public bool CanPublishName => !_disposed && _auth != null && _auth.IsAuthorized && _backend != null;

        /// <summary>The base of the name other players see now ("" before it was read).</summary>
        public string PublishedBaseName => string.IsNullOrEmpty(OnlineFullName) ? string.Empty : CommanderNamePolicy.BaseName(OnlineFullName);

        /// <summary>Gives a guest (never a Google / typed name) a random sci-fi name once; also "Randomize Name".</summary>
        public bool EnsureGuestName(bool reroll = false)
        {
            if (_profile == null) return false;
            CommanderNameSource source = _profile.NameSource;
            bool guestLike = source == CommanderNameSource.GuestRandom
                             || (source == CommanderNameSource.LegacyDefault && IsDefaultLocalName(_profile.DisplayName));
            if (!guestLike) return false;
            if (source == CommanderNameSource.GuestRandom && !reroll) return false; // persisted: never re-rolled by itself
            string name = GuestNameGenerator.Generate(_random, _profile.GoogleDisplayName, _profile.DisplayName);
            _profile.SetCommanderName(name, CommanderNameSource.GuestRandom);
            Raise();
            return true;
        }

        /// <summary>The player's answer to "Use this name publicly?" (asked once per account).</summary>
        public async Task<NameChangeResult> ResolvePublicNameAsync(PublicNameConsent choice, string editedName = null)
        {
            if (_profile == null) return new NameChangeResult(NameChangeStatus.Failed, "No profile.");
            switch (choice)
            {
                case PublicNameConsent.KeepCurrentName:
                    _profile.SetPublicNameConsent(PublicNameConsent.KeepCurrentName);
                    Raise();
                    return new NameChangeResult(NameChangeStatus.Unchanged, "Your public name stays the same.");
                case PublicNameConsent.UseGoogleName:
                {
                    string candidate = GooglePublicCandidate;
                    if (candidate == null) return new NameChangeResult(NameChangeStatus.Invalid, "That Google name cannot be used publicly - edit it instead.");
                    NameChangeResult r = await RenameAsync(candidate);
                    if (r.Succeeded) _profile.SetPublicNameConsent(PublicNameConsent.UseGoogleName);
                    return r;
                }
                case PublicNameConsent.EditedName:
                {
                    NameChangeResult r = await RenameAsync(editedName);
                    if (r.Succeeded) _profile.SetPublicNameConsent(PublicNameConsent.EditedName);
                    return r;
                }
                default:
                    return new NameChangeResult(NameChangeStatus.Unchanged, string.Empty);
            }
        }
    }
}
