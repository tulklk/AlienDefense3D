using System;
using System.Threading.Tasks;
using AlienDefense.Online.Authentication;
using AlienDefense.Online.Identity;
using AlienDefense.Save;

namespace AlienDefense.Online.Accounts
{
    /// <summary>Keeps the LOCAL SAVE bound to the AUTHENTICATED Unity Player ID (GALACTIC IDENTITY 10). App-lifetime, owned by
    /// ApplicationCompositionRoot (no singleton, no second auth manager): it listens to the one PlayerAuthenticationService.
    ///
    /// Every Player ID change (startup sign-in, sign out, returning sign-in, session replaced) goes through Bind:
    ///   flush the current save -> AccountSaveStore.Bind -> same account (nothing) / legacy or pending save assigned to its
    ///   owner (same data) / another account's own save loaded or a fresh one created (profile REPLACED, epoch++,
    ///   AccountChanged) / RecoveryRequired (saves suspended - the current data is never written as another account's).
    ///
    /// Sign Out / returning sign-in are wrapped: feature gate, single flight, current save flushed first; the auth service
    /// rolls its own session back on failure, and Bind only ever follows a CONFIRMED Player ID.</summary>
    public sealed class AccountSessionCoordinator : IDisposable
    {
        private readonly IPlayerAuthenticationService _auth;
        private readonly IPlayerAccountSwitcher _switcher;
        private readonly PlayerProfileService _profile;
        private readonly AccountSaveStore _store;
        private readonly Func<PlayerProfileSaveData> _createDefault;
        private readonly PlayerDisplayNameService _names;
        private readonly Action<string> _log;
        private bool _disposed;

        public AccountSessionCoordinator(IPlayerAuthenticationService auth, IPlayerAccountSwitcher switcher, PlayerProfileService profile,
            AccountSaveStore store, Func<PlayerProfileSaveData> createDefault, AccountFeatureGates gates, PlayerDisplayNameService names = null,
            Action<string> log = null)
        {
            _auth = auth;
            _switcher = switcher;
            _profile = profile;
            _store = store;
            _createDefault = createDefault;
            Gates = gates ?? AccountFeatureGates.AllOff();
            _names = names;
            _log = log;
            if (_auth != null) _auth.PlayerIdChanged += HandlePlayerIdChanged;
            if (_auth != null && _auth.IsAuthorized && !string.IsNullOrEmpty(_auth.PlayerId)) Bind(_auth.PlayerId);
        }

        public AccountFeatureGates Gates { get; }

        /// <summary>Development prototype of cross-device progression (null where the gate is off).</summary>
        public CloudProgressService CloudProgress { get; set; }

        /// <summary>Incremented every time another account's data becomes active (callbacks captured with an older
        /// epoch must not touch the profile).</summary>
        public int Epoch { get; private set; }

        public bool IsSwitching { get; private set; }
        public bool RecoveryRequired { get; private set; }
        public AccountBindResult LastBind { get; private set; } = AccountBindResult.Refused;
        public AccountSlotKind? Slot => _store != null ? _store.CurrentKind : (AccountSlotKind?)null;

        public bool CanSignOut => Gates.SignOut && _store != null && !IsSwitching && !RecoveryRequired;
        public bool CanReturningSignIn => Gates.ReturningSignIn && _store != null && !IsSwitching && !RecoveryRequired;

        /// <summary>Main thread: the active profile was replaced by another account's - screens must reload.</summary>
        public event Action AccountChanged;

        /// <summary>Main thread, before a sign out / account switch starts (it may still be cancelled or fail): the current
        /// account is still signed in. Handlers must not block.</summary>
        public event Action SwitchStarting;

        public async Task<AccountSwitchResult> SignOutAsync()
        {
            if (!CanSignOut || _switcher == null) return RecoveryRequired ? AccountSwitchResult.RecoveryRequired : AccountSwitchResult.Disabled;
            return await RunSwitchAsync(() => _switcher.SignOutToGuestAsync(), clearGoogleCredential: true);
        }

        public async Task<AccountSwitchResult> ReturningSignInAsync(string providerKey)
        {
            if (!CanReturningSignIn || _switcher == null) return RecoveryRequired ? AccountSwitchResult.RecoveryRequired : AccountSwitchResult.Disabled;
            return await RunSwitchAsync(() => _switcher.SignInWithProviderAsync(providerKey), clearGoogleCredential: false);
        }

        private async Task<AccountSwitchResult> RunSwitchAsync(Func<Task<AccountSwitchResult>> operation, bool clearGoogleCredential)
        {
            if (IsSwitching) return AccountSwitchResult.Busy;
            IsSwitching = true;
            SwitchStarting?.Invoke();
            _profile?.FlushPendingSave(); // the current account's progress is on disk before its identity changes
            try
            {
                AccountSwitchResult result = await operation();
                if (_disposed) return result;
                if (result == AccountSwitchResult.Switched && RecoveryRequired) return AccountSwitchResult.RecoveryRequired;
                if (result == AccountSwitchResult.Switched && clearGoogleCredential) GoogleAccountAuthProvider.ClearCredentialState();
                return result;
            }
            finally
            {
                IsSwitching = false;
            }
        }

        private void HandlePlayerIdChanged(string playerId)
        {
            if (_disposed || string.IsNullOrEmpty(playerId)) return; // signed out / offline: keep playing the current save
            Bind(playerId);
        }

        private void Bind(string playerId)
        {
            if (_store == null || _profile == null) return;
            _profile.FlushPendingSave();
            AccountBindResult result = _store.Bind(playerId, _profile.DataForAccountStore, _createDefault, out SaveService service, out PlayerProfileSaveData data);
            LastBind = result;
            switch (result)
            {
                case AccountBindResult.AlreadyBound:
                case AccountBindResult.ClaimedLegacy:
                case AccountBindResult.ClaimedPending:
                    RecoveryRequired = false;
                    _profile.SuspendSaves(false);
                    _profile.RebindSaveLocation(service);
                    _profile.FlushPendingSave();
                    if (result != AccountBindResult.AlreadyBound) _log?.Invoke("[Accounts] Save assigned to Commander " + PlayerAuthenticationService.ShortId(playerId) + " (" + result + ").");
                    break;
                case AccountBindResult.LoadedExisting:
                case AccountBindResult.CreatedNew:
                    RecoveryRequired = false;
                    _profile.SuspendSaves(false);
                    _profile.ReplaceAccountProfile(service, data);
                    Epoch++;
                    if (result == AccountBindResult.CreatedNew) _names?.EnsureGuestName();
                    _log?.Invoke("[Accounts] Active save is now Commander " + PlayerAuthenticationService.ShortId(playerId) + " (" + result + ", epoch " + Epoch + ").");
                    AccountChanged?.Invoke();
                    break;
                case AccountBindResult.RecoveryRequired:
                    // The identity changed but its save could not be verified: freeze writes so the data on screen (the
                    // previous account's) is never saved as anybody else's. Nothing is deleted.
                    RecoveryRequired = true;
                    _profile.SuspendSaves(true);
                    _log?.Invoke("[Accounts] RECOVERY REQUIRED for Commander " + PlayerAuthenticationService.ShortId(playerId) + " - saves paused, nothing overwritten.");
                    AccountChanged?.Invoke();
                    break;
            }
        }

        public void Dispose()
        {
            _disposed = true;
            if (_auth != null) _auth.PlayerIdChanged -= HandlePlayerIdChanged;
        }
    }
}
