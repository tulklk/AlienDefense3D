using System.Threading.Tasks;
using AlienDefense.Core;
using AlienDefense.Online.Authentication;
using AlienDefense.Online.Identity;
using AlienDefense.Save;
using AlienDefense.UI.Profile;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Account
{
    /// <summary>Drives GALACTIC IDENTITY (Commander Access Center), the "Continue with Google" entry on the Profile card
    /// and the small connection dot on the MainMenu avatar - all from the app's one IPlayerAuthenticationService
    /// (received through ApplicationServices; never looked up).
    ///
    /// Truth only: "Connected with Google" appears after Unity Authentication confirmed the link with the SAME Player ID
    /// (the linked state is read back from the server identities, never a local flag). Google Play Games is shown as a
    /// separate platform status. Switching Commander (returning Google account, back to guest) always asks first and
    /// never deletes the guest session. Nothing opens by itself.</summary>
    public sealed class AccountCenterPresenter : MonoBehaviour
    {
        [SerializeField] private AccountCenterView _view;
        [SerializeField] [Tooltip("Small status dot next to the MainMenu avatar (optional).")]
        private Image _menuStatusDot;
        [SerializeField] private Sprite _avatarSprite;
        [SerializeField] [Tooltip("Privacy policy URL source (same asset as Settings).")]
        private AlienDefense.UI.Profile.ProfileSettingsConfig _settingsConfig;

        [Header("Profile card entry (built by menu 48)")]
        [SerializeField] private Button _profileGoogleButton;
        [SerializeField] private TMP_Text _profileGoogleLabel;
        [SerializeField] private Image _profileGoogleCheck;
        [SerializeField] private TMP_Text _profileStatusLabel;

        private const string HelpText =
            "<b>CONTINUE WITH GOOGLE</b>\n" +
            "• Connects your Google account to this Commander's online identity (Unity Player ID). The Player ID and rankings stay the same.\n" +
            "• Lets you sign back into this Commander later with the same Google account.\n\n" +
            "<b>COMMANDER NAME</b>\n" +
            "• Your Google name is shown only to you until you choose to use it publicly. A name you type and save appears on the Leaderboard (letters without accents).\n\n" +
            "<b>SIGN OUT</b>\n" +
            "• Returns this device to Guest Mode. Your Google Commander is not deleted or unlinked - sign in with Google to return to it.\n\n" +
            "<b>GOOGLE PLAY GAMES</b>\n" +
            "• On Android, Play Games signs you in automatically and Google may show its welcome banner. It never replaces your Commander.\n\n" +
            "<b>PROGRESS</b>\n" +
            "• Progress (campaign, coins, gems, towers, inventory, base) is saved on this device for each Commander separately. Coins, gems and items are not uploaded to the cloud.\n\n" +
            "<b>ACCOUNT ALREADY CONNECTED?</b>\n" +
            "• A Google account can belong to one Commander only. Nothing is overwritten - you can keep this Commander or explicitly switch.\n\n" +
            "<b>SECURITY</b>\n" +
            "• Sign-in tokens are handled by Google and Unity Authentication - never shown on screen or saved in your game file.";

        /// <summary>Production builds keep the legacy single save (account-bound save not approved there yet): the
        /// progress line must not promise per-Commander saves.</summary>
        private const string HelpTextLegacySave =
            "<b>CONTINUE WITH GOOGLE</b>\n" +
            "• Connects your Google account to this Commander's online identity (Unity Player ID). The Player ID and rankings stay the same.\n" +
            "• Lets you sign back into this Commander later with the same Google account.\n\n" +
            "<b>COMMANDER NAME</b>\n" +
            "• Your Google name is shown only to you until you choose to use it publicly. A name you type and save appears on the Leaderboard (letters without accents).\n\n" +
            "<b>GOOGLE PLAY GAMES</b>\n" +
            "• On Android, Play Games signs you in automatically and Google may show its welcome banner. It never replaces your Commander.\n\n" +
            "<b>WHAT STAYS ON THIS DEVICE</b>\n" +
            "• Game progress is stored on this device (campaign, coins, gems, towers, inventory, base). Connecting an account does not upload, merge or replace it.\n\n" +
            "<b>ACCOUNT ALREADY CONNECTED?</b>\n" +
            "• A Google account can belong to one Commander only. Nothing is overwritten.\n\n" +
            "<b>SECURITY</b>\n" +
            "• Sign-in tokens are handled by Google and Unity Authentication - never shown on screen or saved in your game file.";

        public const string SignOutTitle = "SIGN OUT?";
        public const string SignOutBody = "You will return to Guest Mode. Your linked Commander remains available.";
        public const string PublicNameTitle = "Use this name publicly?";
        public const string EditNameNote = "Your public name appears on the Leaderboard.";

        private IPlayerAuthenticationService _auth;
        private IPlayerAccountSwitcher _switcher;
        private IPlatformSignInStatus _platform;
        private PlayerProfileService _profile;
        private IPlayerDisplayNameService _names;
        private AlienDefense.Settings.SettingsService _settings;
        private AlienDefense.Progression.PlayerLevelCurve _levels;
        private IdentityOperation _operation = IdentityOperation.None;
        private IdentityOutcome _outcome = IdentityOutcome.None;
        private AlienDefense.Online.Accounts.AccountSessionCoordinator _accounts;
        private PlayerDisplayNameService _nameService;
        private string _notice;
        private IdentityTone _noticeTone;
        private string _generatedName;
        private bool _closePageAfterEdit;
        private bool _consentShownThisOpen;
        private bool _subscribed;
        private bool _viewHooked;
        private bool _dirty;
        private float _countdownTick;

        public bool IsAvailable => _view != null && _auth != null;
        public bool HasNameEditor => _view != null && _view.EditNamePopup != null && _nameService != null;
        public bool IsOpen => _view != null && _view.IsOpen;
        public IdentityOperation Operation => _operation;

        public void Initialize(ApplicationServices services)
        {
            _auth = services != null ? services.PlayerAuthentication : null;
            _switcher = _auth as IPlayerAccountSwitcher;
            _platform = (_auth as IAuthProviderDirectory)?.FindProvider(AuthProviderKeys.GooglePlayGames) as IPlatformSignInStatus;
            _profile = services != null ? services.PlayerProfileService : null;
            _names = services != null ? services.PlayerNames : null;
            _settings = services != null ? services.SettingsService : null;
            _levels = services != null ? services.PlayerLevels : null;
            _accounts = services != null ? services.Accounts : null;
            _nameService = _names as PlayerDisplayNameService;
            if (_names != null) _names.NameChanged += HandleNameChanged;
            if (_settings != null) _settings.SettingsChanged += HandleSettingsChanged;
            if (_platform != null) _platform.PlatformStateChanged += MarkDirty;
            HookView();
            if (_view != null) _view.gameObject.SetActive(false);
            if (_profileGoogleButton != null) _profileGoogleButton.onClick.AddListener(HandleProfileGoogle);

            if (_auth != null && !_subscribed)
            {
                _subscribed = true;
                _auth.StateChanged += HandleStateChanged;
                _auth.PlayerIdChanged += HandlePlayerIdChanged;
            }

            RefreshIndicators();
        }

        private void HookView()
        {
            if (_view == null || _viewHooked) return;
            _viewHooked = true;
            _view.CloseClicked += Close;
            _view.GoogleClicked += HandleGoogle;
            _view.SecondaryClicked += HandleSecondary;
            _view.CopyClicked += HandleCopy;
            _view.HelpClicked += HandleHelp;
            _view.PrivacyClicked += HandlePrivacy;
            _view.RetryClicked += HandleRetry;
            _view.ConflictSwitchClicked += HandleConflictSwitch;
            _view.EditNameClicked += HandleEditName;
            _view.SignOutClicked += HandleSignOut;
            _view.ConsentChosen += HandleConsent;
            _view.EditNameBackRequested += HandleEditCancelled;
            if (_view.EditNamePopup != null)
            {
                _view.EditNamePopup.Saved += HandleEditSaved;
                _view.EditNamePopup.Cancelled += HandleEditCancelled;
                _view.EditNamePopup.AlternateClicked += HandleEditAlternate;
            }
        }

        private void OnDestroy()
        {
            if (_names != null) _names.NameChanged -= HandleNameChanged;
            if (_settings != null) _settings.SettingsChanged -= HandleSettingsChanged;
            if (_platform != null) _platform.PlatformStateChanged -= MarkDirty;
            if (_profileGoogleButton != null) _profileGoogleButton.onClick.RemoveListener(HandleProfileGoogle);
            if (_view != null && _viewHooked)
            {
                _view.CloseClicked -= Close;
                _view.GoogleClicked -= HandleGoogle;
                _view.SecondaryClicked -= HandleSecondary;
                _view.CopyClicked -= HandleCopy;
                _view.HelpClicked -= HandleHelp;
                _view.PrivacyClicked -= HandlePrivacy;
                _view.RetryClicked -= HandleRetry;
                _view.ConflictSwitchClicked -= HandleConflictSwitch;
                _view.EditNameClicked -= HandleEditName;
                _view.SignOutClicked -= HandleSignOut;
                _view.ConsentChosen -= HandleConsent;
                _view.EditNameBackRequested -= HandleEditCancelled;
                if (_view.EditNamePopup != null)
                {
                    _view.EditNamePopup.Saved -= HandleEditSaved;
                    _view.EditNamePopup.Cancelled -= HandleEditCancelled;
                    _view.EditNamePopup.AlternateClicked -= HandleEditAlternate;
                }

                _viewHooked = false;
            }

            if (_auth != null && _subscribed)
            {
                _auth.StateChanged -= HandleStateChanged;
                _auth.PlayerIdChanged -= HandlePlayerIdChanged;
                _subscribed = false;
            }
        }

        public void Open()
        {
            if (_view == null) return;
            if (_operation == IdentityOperation.None) _outcome = IdentityOutcome.None;
            _view.ReducedMotion = _settings != null && _settings.Current.ReducedMotion;
            _consentShownThisOpen = false;
            _closePageAfterEdit = false;
            _view.Show();
            Refresh();
            // Opening the account screen is an explicit "show me the truth" moment: re-read the name once if it never
            // loaded this session (no polling otherwise).
            if (_names != null && _names.SyncState != NameSyncState.Online && _names.SyncState != NameSyncState.Loading) _ = _names.RefreshAsync();
            MaybeAskPublicName();
        }

        /// <summary>Player Profile "Edit Name": the one name editor (private name + Leaderboard name). Closing the
        /// editor closes the page too, so the player lands back on the Profile.</summary>
        public void OpenEditName()
        {
            if (_view == null || _view.EditNamePopup == null) return;
            Open();
            _consentShownThisOpen = true; // one popup at a time
            _view.HideConsent();
            ShowEditName();
            _closePageAfterEdit = true;
        }

        public void Close() => _view?.Hide();

        public bool TryHandleBack() => _view != null && _view.TryHandleBack();

        // ------------------------------------------------------------------ state -> UI

        private void MarkDirty() => _dirty = true; // platform callbacks may arrive outside our frame - refresh in Update

        private void HandleStateChanged(PlayerAuthState state)
        {
            if (this == null) return;
            RefreshIndicators();
            if (IsOpen) Refresh();
        }

        private void HandlePlayerIdChanged(string playerId)
        {
            if (this == null) return;
            RefreshIndicators();
            if (IsOpen) Refresh();
        }

        private void HandleNameChanged()
        {
            if (this != null && IsOpen) Refresh();
        }

        private void HandleSettingsChanged(GameSettings settings)
        {
            if (this != null && _view != null) _view.ReducedMotion = settings.ReducedMotion;
        }

        private void Update()
        {
            if (_dirty)
            {
                _dirty = false;
                RefreshIndicators();
                if (IsOpen) Refresh();
            }

            // the "retry in Ns" line: refresh once a second while visible
            if (!IsOpen || _auth == null || _auth.SecondsUntilAutoRetry < 0f) return;
            _countdownTick -= Time.unscaledDeltaTime;
            if (_countdownTick > 0f) return;
            _countdownTick = 1f;
            Refresh();
        }

        /// <summary>Snapshot of the real services for the pure model.</summary>
        public IdentityInputs CaptureInputs()
        {
            var i = new IdentityInputs
            {
                State = _auth != null ? _auth.State : PlayerAuthState.NotInitialized,
                Operation = _operation,
                Outcome = _outcome,
                SecondsUntilRetry = -1f,
                PlatformState = _platform != null ? _platform.PlatformState : PlatformSignInState.NotAvailable,
                PlatformName = _platform != null ? _platform.PlatformDisplayName : string.Empty
            };
            if (_auth == null)
            {
                i.GoogleUnavailableReason = "Online services are not set up in this build.";
                return i;
            }

            i.AuthBusy = _auth.IsBusy;
            i.Authorized = _auth.IsAuthorized;
            i.PlayerId = _auth.PlayerId;
            i.GoogleLinked = _auth.IsLinkedTo(AuthProviderKeys.Google);
            i.PlayGamesLinked = _auth.IsLinkedTo(AuthProviderKeys.GooglePlayGames);
            i.GoogleAvailable = _auth.IsProviderAvailable(AuthProviderKeys.Google);
            IExternalAuthProvider google = (_auth as IAuthProviderDirectory)?.FindProvider(AuthProviderKeys.Google);
            i.GoogleUnavailableReason = i.GoogleAvailable ? null : google != null ? google.UnavailableReason : "Google sign-in is not available in this build.";
            i.ExternalSession = _switcher != null && _switcher.IsExternalSession;
            i.CanReturnToGuest = _switcher != null && _switcher.CanReturnToGuest;
            i.SecondsUntilRetry = _auth.SecondsUntilAutoRetry;
            i.Environment = _auth.EnvironmentName;
            i.SignOutAllowed = _accounts != null && _accounts.CanSignOut;
            i.ReturningSignInAllowed = _accounts != null && _accounts.CanReturningSignIn;
            i.RecoveryRequired = _accounts != null && _accounts.RecoveryRequired;
            i.NamesAvailable = _nameService != null && _view != null && _view.EditNamePopup != null;
            i.NoticeText = _notice;
            i.NoticeTone = _noticeTone;
            return i;
        }

        private void Refresh()
        {
            if (_view == null) return;
            // One commander name everywhere (Unity Player Names); the "#tag" tells two equal names apart.
            string name = _names != null ? _names.CommanderName : _profile != null ? _profile.DisplayName : "Commander";
            string tag = _names != null ? _names.NameTag : string.Empty;
            if (!string.IsNullOrEmpty(tag)) name += "<size=70%><color=#8FB3D9> #" + tag + "</color></size>";
            int level = _levels != null && _profile != null ? _levels.Evaluate(_profile.PlayerExperience).Level : 0;
            string playerId = _auth != null ? _auth.PlayerId : null;
            _view.SetCommander(_avatarSprite, name, level > 0 ? "COMMANDER LEVEL " + level : string.Empty,
                GalacticIdentityModel.IdLine(playerId, _auth != null ? _auth.State : PlayerAuthState.NotInitialized),
                !string.IsNullOrEmpty(playerId));
            _view.Render(GalacticIdentityModel.Build(CaptureInputs()));
            _view.SetPrivacyAvailable(HasPrivacyPolicy);
            RefreshIndicators();
        }

        private void RefreshIndicators()
        {
            PlayerAuthState state = _auth != null ? _auth.State : PlayerAuthState.NotInitialized;
            bool online = state == PlayerAuthState.AuthenticatedAnonymous || state == PlayerAuthState.AuthenticatedLinked;
            bool google = online && _auth != null && _auth.IsLinkedTo(AuthProviderKeys.Google);
            if (_menuStatusDot != null)
            {
                _menuStatusDot.color = online ? AccountCenterView.ToneInfo
                    : state == PlayerAuthState.Initializing || state == PlayerAuthState.SigningIn || state == PlayerAuthState.SessionExpired ? AccountCenterView.ToneWarning
                    : AccountCenterView.ToneNeutral;
            }

            // Profile card entry: the branded white button + a one-line status above it (a quiet reminder, never a popup)
            if (_profileGoogleLabel != null) _profileGoogleLabel.text = google ? "Connected with Google" : "Continue with Google"; // one line, centred on the button
            if (_profileGoogleCheck != null) _profileGoogleCheck.gameObject.SetActive(google);
            if (_profileStatusLabel != null)
            {
                _profileStatusLabel.text = google ? "GOOGLE CONNECTED" : online ? "GUEST COMMANDER" : "OFFLINE";
                // the Profile card is light: darker tones keep the line readable there
                _profileStatusLabel.color = google ? new Color(0.09f, 0.52f, 0.25f, 1f) : online ? new Color(0.72f, 0.38f, 0f, 1f) : new Color(0.29f, 0.35f, 0.44f, 1f);
            }
        }

        // ------------------------------------------------------------------ actions

        /// <summary>Profile "Continue with Google": opens Galactic Identity and, for a guest, starts the Google link right
        /// away (one tap). Already connected / not available: just shows the screen.</summary>
        private void HandleProfileGoogle()
        {
            Open();
            IdentityViewModel m = GalacticIdentityModel.Build(CaptureInputs());
            if (m.GoogleInteractable) HandleGoogle();
        }

        private void HandleGoogle()
        {
            if (_auth == null || _operation != IdentityOperation.None) return; // no double submit
            if (_auth.IsLinkedTo(AuthProviderKeys.Google)) return;
            _ = RunLinkAsync();
        }

        private async Task RunLinkAsync()
        {
            _operation = IdentityOperation.LinkingGoogle;
            _outcome = IdentityOutcome.None;
            Refresh();
            AccountLinkResult result;
            try
            {
                result = await _auth.LinkProviderAsync(AuthProviderKeys.Google);
            }
            finally
            {
                _operation = IdentityOperation.None;
            }

            if (this == null) return; // MainMenu unloaded while the Google sheet was open
            _outcome = GalacticIdentityModel.OutcomeOf(result);
            if (IsOpen) Refresh();
            if (result == AccountLinkResult.Linked && _auth.IsLinkedTo(AuthProviderKeys.Google))
            {
                _view.PlaySuccess();
                _consentShownThisOpen = false;
                MaybeAskPublicName(); // the Google name is private until the player answers
            }
            else if (result != AccountLinkResult.Cancelled && result != AccountLinkResult.Busy) _view.PlayError();
        }

        private void HandleSecondary()
        {
            if (_switcher == null || _operation != IdentityOperation.None) return;
            IdentityViewModel m = GalacticIdentityModel.Build(CaptureInputs());
            switch (m.SecondaryAction)
            {
                case IdentitySecondaryAction.SignInWithGoogle:
                    ConfirmSignIn(false);
                    break;
                case IdentitySecondaryAction.ReturnToGuest:
                    _view.Confirm("SWITCH BACK TO GUEST?",
                        "Your guest Commander saved on this device becomes active again.\n\n" +
                        "Your Google Commander stays connected to your Google account - you can sign in to it again here at any time.\n\n" +
                        "Progress stored on this device is not changed.",
                        "SWITCH TO GUEST", () => _ = RunReturnToGuestAsync());
                    break;
            }
        }

        private void HandleConflictSwitch()
        {
            if (_operation != IdentityOperation.None) return;
            _view.HideConflict();
            if (_accounts == null || !_accounts.CanReturningSignIn) return; // the button is hidden then; never a raw switch
            ConfirmSignIn(true);
        }

        private void ConfirmSignIn(bool fromConflict)
        {
            string guestId = GalacticIdentityModel.ShortId(_auth != null ? _auth.PlayerId : null);
            string lead = fromConflict
                ? "You will switch to the Commander that already owns this Google account."
                : "You will switch to the Commander connected to your Google account. If that Google account has no Commander yet, nothing changes.";
            _view.Confirm("SIGN IN WITH GOOGLE?",
                lead + "\n\n" +
                "Your current Commander (ID " + guestId + ") is NOT deleted: its progress stays saved on this device.\n\n" +
                "Each Commander keeps its own progress: you will see the progress of the Commander you sign in to.",
                "SWITCH COMMANDER", () => _ = RunSignInAsync());
        }

        /// <summary>Returning player: always through the coordinator (feature gate, current save flushed, the new
        /// Commander's own save bound after the server confirmed the Player ID).</summary>
        private async Task RunSignInAsync()
        {
            if (_operation != IdentityOperation.None) return;
            _operation = IdentityOperation.SigningIn;
            _outcome = IdentityOutcome.None;
            Refresh();
            AccountSwitchResult result;
            try
            {
                result = _accounts != null ? await _accounts.ReturningSignInAsync(AuthProviderKeys.Google) : AccountSwitchResult.Disabled;
            }
            finally
            {
                _operation = IdentityOperation.None;
            }

            if (this == null) return; // the Commander changed: MainMenu reloads with its data
            _outcome = GalacticIdentityModel.OutcomeOf(result, false);
            if (IsOpen) Refresh();
            if (result == AccountSwitchResult.Switched) _view.PlaySuccess();
            else if (result != AccountSwitchResult.Cancelled && result != AccountSwitchResult.Busy) _view.PlayError();
        }

        // ------------------------------------------------------------------ Sign Out

        private void HandleSignOut()
        {
            if (_operation != IdentityOperation.None || _accounts == null || !_accounts.CanSignOut) return;
            _view.Confirm(SignOutTitle, SignOutBody, "SIGN OUT", () => _ = RunSignOutAsync());
        }

        private async Task RunSignOutAsync()
        {
            if (_operation != IdentityOperation.None || _accounts == null) return;
            _operation = IdentityOperation.SigningOut;
            _outcome = IdentityOutcome.None;
            Refresh();
            AccountSwitchResult result;
            try
            {
                result = await _accounts.SignOutAsync();
            }
            finally
            {
                _operation = IdentityOperation.None;
            }

            if (this == null) return; // Guest Mode data loaded: MainMenu reloads
            _outcome = result == AccountSwitchResult.Switched ? IdentityOutcome.SignedOut : GalacticIdentityModel.OutcomeOf(result, true);
            if (IsOpen) Refresh();
            if (result != AccountSwitchResult.Switched && result != AccountSwitchResult.Busy) _view.PlayError();
        }

        // ------------------------------------------------------------------ Edit Name / public name

        private void HandleEditName()
        {
            if (_operation != IdentityOperation.None) return;
            _closePageAfterEdit = false;
            ShowEditName();
        }

        private void ShowEditName()
        {
            EditNamePopupView popup = _view.EditNamePopup;
            if (popup == null || _nameService == null) return;
            _generatedName = null;
            popup.Show(_nameService.CommanderName, CommanderNameText.PrivateMaxLength);
            popup.SetNote(EditNameNote);
            popup.SetAlternate(IsGoogleCommander ? "USE GOOGLE NAME" : "RANDOMIZE");
        }

        /// <summary>Linked now, or (offline, when the server identities are unknown) this account's save already holds a
        /// verified Google name: such a Commander is never offered a random guest name.</summary>
        private bool IsGoogleCommander => (_auth != null && _auth.IsLinkedTo(AuthProviderKeys.Google))
                                          || (_profile != null && !string.IsNullOrEmpty(_profile.GoogleDisplayName));

        private void HandleEditCancelled()
        {
            _view.EditNamePopup?.Hide();
            if (_closePageAfterEdit) Close();
            _closePageAfterEdit = false;
        }

        private async void HandleEditAlternate()
        {
            EditNamePopupView popup = _view.EditNamePopup;
            if (popup == null || _nameService == null || _operation != IdentityOperation.None) return;
            if (!IsGoogleCommander)
            {
                _generatedName = _nameService.GenerateGuestName();
                popup.SetText(_generatedName);
                return;
            }

            _operation = IdentityOperation.SavingName;
            popup.SetBusy(true);
            NameEditOutcome outcome;
            try
            {
                outcome = await CommanderNameEditFlow.UseGoogleNameAsync(_nameService, _profile, _switcher);
            }
            catch (System.Exception e)
            {
                Debug.LogException(e); // a real defect stays visible; the popup must not stay locked
                outcome = new NameEditOutcome(false, "The name could not be changed. Please try again.", null);
            }
            finally
            {
                _operation = IdentityOperation.None;
            }

            if (this == null || _view == null || _view.EditNamePopup == null) return;
            popup.SetBusy(false);
            if (!outcome.Saved)
            {
                popup.SetError(outcome.Error);
                return;
            }

            popup.Hide();
            SetNotice(outcome.Notice, IdentityTone.Success);
            if (outcome.AskPublic) ShowConsent(); // the Google name stays private until answered
            else FinishEdit();
        }

        private async void HandleEditSaved(string raw)
        {
            EditNamePopupView popup = _view.EditNamePopup;
            if (popup == null || _nameService == null || _operation != IdentityOperation.None) return;
            bool generated = _generatedName != null && string.Equals(raw, _generatedName, System.StringComparison.Ordinal);
            _operation = IdentityOperation.SavingName;
            popup.SetError(null);
            popup.SetBusy(true);
            NameEditOutcome outcome;
            try
            {
                outcome = await CommanderNameEditFlow.SaveAsync(_nameService, raw, generated);
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                outcome = new NameEditOutcome(false, "The name could not be saved. Please try again.", null);
            }
            finally
            {
                _operation = IdentityOperation.None;
            }

            if (this == null || _view == null || _view.EditNamePopup == null) return;
            popup.SetBusy(false);
            if (!outcome.Saved)
            {
                popup.SetError(outcome.Error);
                return;
            }

            popup.Hide();
            SetNotice(outcome.Notice, outcome.PublicPending ? IdentityTone.Warning : IdentityTone.Success);
            FinishEdit();
        }

        private void FinishEdit()
        {
            if (_closePageAfterEdit) Close();
            _closePageAfterEdit = false;
            if (IsOpen) Refresh();
        }

        private void SetNotice(string text, IdentityTone tone)
        {
            _notice = text;
            _noticeTone = tone;
            _outcome = string.IsNullOrEmpty(text) ? IdentityOutcome.None : IdentityOutcome.Notice;
            if (IsOpen) Refresh();
        }

        /// <summary>Asks "Use this name publicly?" once per open while the Google name is private and unanswered.</summary>
        private void MaybeAskPublicName()
        {
            if (_consentShownThisOpen || !IsOpen || _nameService == null || !_nameService.NeedsPublicNameDecision) return;
            if (_auth == null || !_auth.IsAuthorized || _view.IsEditNameOpen || _view.IsConfirmOpen || _view.IsConflictOpen) return;
            ShowConsent();
        }

        private void ShowConsent()
        {
            if (_nameService == null) return;
            string candidate = _nameService.GooglePublicCandidate;
            if (candidate == null)
            {
                FinishEdit();
                return;
            }

            _consentShownThisOpen = true;
            _view.ShowConsent("Show <b>" + candidate + "</b> as your Commander name on the Leaderboard?\n\n" +
                              "Other Commanders will see it. Your Google account and e-mail are never shown.");
        }

        private async void HandleConsent(int choice)
        {
            if (_nameService == null) return;
            if (choice == 2)
            {
                ShowEditName();
                return;
            }

            if (_operation != IdentityOperation.None) return;
            _operation = IdentityOperation.SavingName;
            Refresh();
            NameChangeResult result;
            try
            {
                result = await _nameService.ResolvePublicNameAsync(choice == 0 ? PublicNameConsent.UseGoogleName : PublicNameConsent.KeepCurrentName);
            }
            finally
            {
                _operation = IdentityOperation.None;
            }

            if (this == null) return;
            if (choice == 0) SetNotice(result.Succeeded ? "Leaderboard name updated to your Google name." : "Leaderboard name not changed: " + result.Message,
                result.Succeeded ? IdentityTone.Success : IdentityTone.Warning);
            else SetNotice("Your Leaderboard name stays the same. You can change it any time with Edit Name.", IdentityTone.Neutral);
            FinishEdit();
        }

        private async Task RunReturnToGuestAsync()
        {
            if (_switcher == null || _operation != IdentityOperation.None) return;
            _operation = IdentityOperation.ReturningToGuest;
            _outcome = IdentityOutcome.None;
            Refresh();
            AccountSwitchResult result;
            try
            {
                result = await _switcher.ReturnToGuestAsync();
            }
            finally
            {
                _operation = IdentityOperation.None;
            }

            if (this == null) return;
            _outcome = GalacticIdentityModel.OutcomeOf(result, true);
            if (IsOpen) Refresh();
            if (result != AccountSwitchResult.Switched && result != AccountSwitchResult.Busy) _view.PlayError();
        }

        private async void HandleRetry()
        {
            if (_auth == null || _auth.IsBusy || _operation != IdentityOperation.None) return;
            _outcome = IdentityOutcome.None;
            Task<bool> retry = _auth.RetryAsync();
            Refresh();
            await retry; // never faults; state events refresh the view
            if (this != null && IsOpen) Refresh();
        }

        private void HandleCopy()
        {
            string id = _auth != null ? _auth.PlayerId : null;
            if (string.IsNullOrEmpty(id)) return;
            GUIUtility.systemCopyBuffer = id; // the full ID goes to the clipboard; the screen shows the short form
            _view.ShowCopied("Player ID copied!");
        }

        private void HandleHelp() => _view.ShowInfo(_accounts != null && _accounts.Gates.AccountBoundSave ? HelpText : HelpTextLegacySave);

        private void HandlePrivacy()
        {
            if (_settingsConfig == null || string.IsNullOrEmpty(_settingsConfig.PrivacyPolicyUrl)) return;
            Application.OpenURL(_settingsConfig.PrivacyPolicyUrl);
        }

        /// <summary>Privacy is only a live button when a URL is configured (no dead buttons).</summary>
        public bool HasPrivacyPolicy => _settingsConfig != null && !string.IsNullOrEmpty(_settingsConfig.PrivacyPolicyUrl);
    }
}
