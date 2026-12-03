using AlienDefense.Online.Authentication;
using AlienDefense.UI.Account;
using NUnit.Framework;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>GALACTIC IDENTITY 7.0 screen states from real-service snapshots (pure model, no scene): guest / connecting /
    /// Google connected / every error / conflict / offline / Editor, the Google-vs-Play-Games separation, and that
    /// "Connected with Google" is never shown without the server's linked identity.</summary>
    public sealed class GalacticIdentityModelTests
    {
        private static IdentityInputs Guest() => new IdentityInputs
        {
            State = PlayerAuthState.AuthenticatedAnonymous,
            Authorized = true,
            PlayerId = "PLAYERabcdef123456",
            GoogleAvailable = true,
            SecondsUntilRetry = -1f,
            Environment = "production",
            PlatformState = PlatformSignInState.NotAvailable
        };

        [Test]
        public void Guest_ContinueWithGoogleIsTheCallToAction()
        {
            IdentityInputs i = Guest();
            i.ReturningSignInAllowed = true; // account-bound save gate on (development)
            IdentityViewModel m = GalacticIdentityModel.Build(i);
            Assert.AreEqual("GALACTIC IDENTITY", m.HeaderTitle);
            Assert.AreEqual("GUEST COMMANDER", m.AccountTitle);
            Assert.AreEqual("ACCOUNT NOT LINKED", m.StatusText);
            Assert.AreEqual("Continue with Google", m.GoogleLabel);
            Assert.AreEqual(GoogleButtonState.Normal, m.GoogleState);
            Assert.IsTrue(m.GoogleInteractable);
            Assert.IsTrue(m.GoogleInvites);
            Assert.AreEqual(IdentitySecondaryAction.SignInWithGoogle, m.SecondaryAction);
            Assert.AreEqual("Already have an account? Sign in", m.SecondaryLabel);
            Assert.AreEqual("ONLINE", m.NetworkLine);
        }

        [Test]
        public void Linking_ShowsLoading_NoSecondRequest()
        {
            IdentityInputs i = Guest();
            i.Operation = IdentityOperation.LinkingGoogle;
            i.AuthBusy = true;
            IdentityViewModel m = GalacticIdentityModel.Build(i);
            Assert.AreEqual(GoogleButtonState.Loading, m.GoogleState);
            Assert.AreEqual("Connecting to Google...", m.GoogleLabel);
            Assert.IsFalse(m.GoogleInteractable, "no double submit");
            Assert.IsFalse(m.SecondaryInteractable);
            Assert.AreEqual("CONNECTING TO GOOGLE...", m.StatusText);
            Assert.IsTrue(m.StatusBusy);
        }

        [Test]
        public void GoogleConnected_OnlyWhenTheServerReportsTheLink()
        {
            IdentityInputs i = Guest();
            i.Outcome = IdentityOutcome.Linked; // claimed, but the server identities do not contain google.com
            Assert.IsFalse(GalacticIdentityModel.Build(i).Connected, "never Connected without the server's identity");

            i.GoogleLinked = true;
            i.State = PlayerAuthState.AuthenticatedLinked;
            IdentityViewModel m = GalacticIdentityModel.Build(i);
            Assert.IsTrue(m.Connected);
            Assert.AreEqual("IDENTITY LINKED", m.HeaderTitle);
            Assert.AreEqual("GOOGLE COMMANDER", m.AccountTitle);
            Assert.AreEqual("GOOGLE ACCOUNT CONNECTED", m.StatusText);
            Assert.AreEqual(GoogleButtonState.Connected, m.GoogleState);
            Assert.AreEqual("Connected with Google", m.GoogleLabel);
            Assert.IsFalse(m.GoogleInteractable);
            Assert.IsFalse(m.SecondaryVisible);
        }

        [Test]
        public void PlayGamesPlatform_IsNotAGoogleAccountLink()
        {
            IdentityInputs i = Guest();
            i.PlatformState = PlatformSignInState.Connected;
            i.PlatformName = "TuPhan1202";
            IdentityViewModel m = GalacticIdentityModel.Build(i);
            Assert.IsFalse(m.Connected, "Play Games platform sign-in does not protect the Commander");
            Assert.AreEqual("GUEST COMMANDER", m.AccountTitle);
            Assert.AreEqual("PLAY GAMES CONNECTED", m.StatusText);
            Assert.AreEqual("Connected as TuPhan1202", m.PlayGamesLine);
            Assert.AreEqual(GoogleButtonState.Normal, m.GoogleState, "Continue with Google stays available");
        }

        [TestCase(PlatformSignInState.NotAvailable, "Available on Android")]
        [TestCase(PlatformSignInState.Connecting, "Connecting...")]
        [TestCase(PlatformSignInState.Offline, "Offline")]
        [TestCase(PlatformSignInState.RequiresSetup, "Needs setup")]
        [TestCase(PlatformSignInState.NotSignedIn, "Not signed in")]
        public void PlayGamesStatus_IsASmallInformationalLine(PlatformSignInState state, string line)
        {
            IdentityInputs i = Guest();
            i.PlatformState = state;
            Assert.AreEqual(line, GalacticIdentityModel.Build(i).PlayGamesLine);
        }

        [Test]
        public void Conflict_ShowsAccountAlreadyConnected_AndChangesNothingElse()
        {
            IdentityInputs i = Guest();
            i.Outcome = GalacticIdentityModel.OutcomeOf(AccountLinkResult.AlreadyLinkedToAnotherPlayer);
            IdentityViewModel m = GalacticIdentityModel.Build(i);
            Assert.IsTrue(m.ShowConflict);
            Assert.AreEqual("GUEST COMMANDER", m.AccountTitle);
            Assert.AreEqual("ACCOUNT ALREADY CONNECTED", GalacticIdentityModel.ConflictTitle);
            StringAssert.Contains("This Google account is linked to another Commander.", GalacticIdentityModel.ConflictBody);
        }

        [TestCase(AccountLinkResult.Cancelled, IdentityTone.Neutral, "Login cancelled")]
        [TestCase(AccountLinkResult.NoProviderAccount, IdentityTone.Warning, "No Google account available")]
        [TestCase(AccountLinkResult.ProviderTokenRejected, IdentityTone.Error, "Authentication configuration error")]
        [TestCase(AccountLinkResult.AlreadyLinkedToAnotherPlayer, IdentityTone.Warning, "linked to another Commander")]
        [TestCase(AccountLinkResult.Timeout, IdentityTone.Warning, "did not respond")]
        [TestCase(AccountLinkResult.ProviderSignInFailed, IdentityTone.Error, "could not complete")]
        [TestCase(AccountLinkResult.ProviderNotConfigured, IdentityTone.Error, "temporarily unavailable")]
        [TestCase(AccountLinkResult.NetworkError, IdentityTone.Warning, "Check your connection")]
        [TestCase(AccountLinkResult.IdentityMismatch, IdentityTone.Error, "not confirmed")]
        [TestCase(AccountLinkResult.Failed, IdentityTone.Error, "could not complete the request")]
        public void Errors_AreFriendly_AndRetryIsATapAway(AccountLinkResult result, IdentityTone tone, string fragment)
        {
            IdentityInputs i = Guest();
            i.Outcome = GalacticIdentityModel.OutcomeOf(result);
            IdentityViewModel m = GalacticIdentityModel.Build(i);
            Assert.AreEqual(tone, m.CardTone);
            StringAssert.Contains(fragment, m.CardMessage);
            Assert.IsTrue(m.GoogleInteractable);
            Assert.IsFalse(m.Connected);
        }

        [Test]
        public void Offline_ShowsRetry_AndBlocksLinking()
        {
            IdentityInputs i = Guest();
            i.State = PlayerAuthState.Offline;
            i.Authorized = false;
            i.SecondsUntilRetry = 14.2f;
            IdentityViewModel m = GalacticIdentityModel.Build(i);
            Assert.AreEqual("OFFLINE", m.StatusText);
            Assert.IsTrue(m.RetryConnectionVisible);
            Assert.IsFalse(m.GoogleInteractable);
            Assert.AreEqual(GoogleButtonState.Disabled, m.GoogleState);
            Assert.AreEqual("OFFLINE  -  RETRY IN 15s", m.NetworkLine);
            Assert.IsFalse(m.SecondaryInteractable, "no returning-player sign-in while offline");
            Assert.AreEqual("COMMANDER", m.AccountTitle, "offline the identities are unknown: never claim GUEST for a maybe-linked account");
            Assert.AreEqual("ID: offline", GalacticIdentityModel.IdLine(null, PlayerAuthState.Offline));
            Assert.AreEqual("ID: not assigned yet", GalacticIdentityModel.IdLine(null, PlayerAuthState.SigningIn));
        }

        [Test]
        public void Editor_GoogleUnavailable_IsADisabledButtonWithAnInfoLine_NeverAFakeLogin()
        {
            IdentityInputs i = Guest();
            i.GoogleAvailable = false;
            i.GoogleUnavailableReason = "Google sign-in works on Android devices.";
            IdentityViewModel m = GalacticIdentityModel.Build(i);
            Assert.AreEqual(GoogleButtonState.Disabled, m.GoogleState);
            Assert.AreEqual("Continue with Google", m.GoogleLabel, "no alarming 'NOT AVAILABLE' label");
            Assert.IsFalse(m.GoogleInteractable);
            Assert.IsFalse(m.SecondaryVisible);
            Assert.AreEqual("Google sign-in works on Android devices.", m.CardMessage);
            Assert.AreEqual(IdentityTone.Neutral, m.CardTone);
        }

        [Test]
        public void ExternalSession_OffersReturnToGuest()
        {
            IdentityInputs i = Guest();
            i.State = PlayerAuthState.AuthenticatedLinked;
            i.GoogleLinked = true;
            i.ExternalSession = true;
            i.CanReturnToGuest = true;
            IdentityViewModel m = GalacticIdentityModel.Build(i);
            Assert.AreEqual(IdentitySecondaryAction.ReturnToGuest, m.SecondaryAction);
            Assert.IsTrue(m.SecondaryInteractable);
        }

        [Test]
        public void DevelopmentEnvironment_IsVisibleOnTheNetworkLine()
        {
            IdentityInputs i = Guest();
            i.Environment = "development";
            Assert.AreEqual("ONLINE  -  DEVELOPMENT", GalacticIdentityModel.Build(i).NetworkLine);
        }

        [Test]
        public void ShortId_NeverShowsTheFullId()
        {
            Assert.AreEqual("…123456", GalacticIdentityModel.ShortId("PLAYERabcdef123456"));
            Assert.AreEqual("-", GalacticIdentityModel.ShortId(null));
        }

        [Test]
        public void SwitchOutcomes_MapToMessages()
        {
            Assert.AreEqual(IdentityOutcome.SwitchedToExternal, GalacticIdentityModel.OutcomeOf(AccountSwitchResult.Switched, false));
            Assert.AreEqual(IdentityOutcome.ReturnedToGuest, GalacticIdentityModel.OutcomeOf(AccountSwitchResult.Switched, true));
            Assert.AreEqual(IdentityOutcome.NoSavedSession, GalacticIdentityModel.OutcomeOf(AccountSwitchResult.NoSavedSession, true));
            Assert.AreEqual(IdentityOutcome.NoProviderAccount, GalacticIdentityModel.OutcomeOf(AccountSwitchResult.NoProviderAccount, false));
            Assert.AreEqual(IdentityOutcome.None, GalacticIdentityModel.OutcomeOf(AccountSwitchResult.Busy, false));
            Assert.AreEqual(IdentityOutcome.AccountNotFound, GalacticIdentityModel.OutcomeOf(AccountSwitchResult.AccountNotFound, false));
            Assert.AreEqual(IdentityOutcome.FeatureDisabled, GalacticIdentityModel.OutcomeOf(AccountSwitchResult.Disabled, true));
            Assert.AreEqual(IdentityOutcome.RecoveryRequired, GalacticIdentityModel.OutcomeOf(AccountSwitchResult.RecoveryRequired, false));
        }

        // ------------------------------------------------------------------ GALACTIC IDENTITY 10 Phase 2

        private static IdentityInputs Connected(bool signOutGate)
        {
            IdentityInputs i = Guest();
            i.State = PlayerAuthState.AuthenticatedLinked;
            i.GoogleLinked = true;
            i.NamesAvailable = true;
            i.SignOutAllowed = signOutGate;
            i.ReturningSignInAllowed = signOutGate;
            return i;
        }

        [Test]
        public void Production_GatesOff_NoReturningSignIn_NoSignOut()
        {
            IdentityInputs guest = Guest(); // gates off = production legacy save
            guest.NamesAvailable = true;
            IdentityViewModel g = GalacticIdentityModel.Build(guest);
            Assert.IsFalse(g.SecondaryVisible, "no account switch where each Commander has no own save");
            Assert.IsFalse(g.SignOutVisible);
            Assert.IsTrue(g.EditNameVisible, "Edit Name works everywhere");
            IdentityViewModel c = GalacticIdentityModel.Build(Connected(false));
            Assert.IsFalse(c.SignOutVisible, "Sign Out stays off until save isolation is approved");
            Assert.IsFalse(c.ConflictSwitchAvailable);
        }

        [Test]
        public void Connected_WithGate_ShowsEditNameAndSignOut_NoLegacyGuestLink()
        {
            IdentityInputs i = Connected(true);
            i.ExternalSession = true;
            i.CanReturnToGuest = true;
            IdentityViewModel m = GalacticIdentityModel.Build(i);
            Assert.IsTrue(m.SignOutVisible);
            Assert.IsTrue(m.SignOutInteractable);
            Assert.IsTrue(m.EditNameVisible);
            Assert.IsFalse(m.SecondaryVisible, "Sign Out replaces 'Switch back to the guest Commander'");
            Assert.AreEqual("GOOGLE ACCOUNT CONNECTED", m.StatusText);
        }

        [Test]
        public void Offline_ExternalSession_NeverOffersTheUngatedGuestSwitch()
        {
            IdentityInputs i = Connected(true);
            i.State = PlayerAuthState.Offline; // the server identities are unknown: not "connected"
            i.Authorized = false;
            i.GoogleLinked = false;
            i.ExternalSession = true;
            i.CanReturnToGuest = true;
            Assert.IsFalse(GalacticIdentityModel.Build(i).SecondaryVisible, "it would bypass the account coordinator");
            i.SignOutAllowed = false;
            Assert.IsFalse(GalacticIdentityModel.Build(i).SecondaryVisible, "and a switch needs the network");
            i.State = PlayerAuthState.AuthenticatedLinked;
            Assert.IsTrue(GalacticIdentityModel.Build(i).SecondaryVisible, "legacy builds keep the link online");
        }

        [Test]
        public void Guest_NeverShowsSignOut()
        {
            IdentityInputs i = Guest();
            i.SignOutAllowed = true;
            i.ReturningSignInAllowed = true;
            i.NamesAvailable = true;
            IdentityViewModel m = GalacticIdentityModel.Build(i);
            Assert.IsFalse(m.SignOutVisible);
            Assert.AreEqual(IdentitySecondaryAction.SignInWithGoogle, m.SecondaryAction);
            Assert.IsTrue(m.ConflictSwitchAvailable);
        }

        [Test]
        public void SigningOut_IsBusy_AndBlocksEveryAction()
        {
            IdentityInputs i = Connected(true);
            i.Operation = IdentityOperation.SigningOut;
            IdentityViewModel m = GalacticIdentityModel.Build(i);
            Assert.AreEqual("SIGNING OUT...", m.StatusText);
            Assert.IsTrue(m.StatusBusy);
            Assert.IsFalse(m.SignOutInteractable);
            Assert.IsFalse(m.EditNameInteractable);
            StringAssert.Contains("Guest Mode", m.CardMessage);
        }

        [Test]
        public void SignedOut_SaysTheLinkedCommanderRemains()
        {
            IdentityInputs i = Guest();
            i.Outcome = IdentityOutcome.SignedOut;
            IdentityViewModel m = GalacticIdentityModel.Build(i);
            Assert.AreEqual(IdentityTone.Success, m.CardTone);
            StringAssert.Contains("linked Commander remains available", m.CardMessage);
        }

        [Test]
        public void RecoveryRequired_ProtectsProgress_AndDisablesEditName()
        {
            IdentityInputs i = Connected(true);
            i.RecoveryRequired = true;
            IdentityViewModel m = GalacticIdentityModel.Build(i);
            Assert.AreEqual("PROGRESS PROTECTED", m.StatusText);
            Assert.AreEqual(IdentityTone.Warning, m.CardTone);
            Assert.IsFalse(m.EditNameInteractable);
        }

        [TestCase(IdentityOutcome.AccountNotFound, "has no Commander yet")]
        [TestCase(IdentityOutcome.FeatureDisabled, "not available in this version")]
        [TestCase(IdentityOutcome.RecoveryRequired, "saving is paused")]
        public void NewSwitchOutcomes_HaveFriendlyMessages(IdentityOutcome outcome, string fragment)
        {
            IdentityInputs i = Guest();
            i.Outcome = outcome;
            StringAssert.Contains(fragment, GalacticIdentityModel.Build(i).CardMessage);
        }

        [Test]
        public void Notice_IsShownWithItsTone()
        {
            IdentityInputs i = Guest();
            i.Outcome = IdentityOutcome.Notice;
            i.NoticeText = "Commander name saved.";
            i.NoticeTone = IdentityTone.Success;
            IdentityViewModel m = GalacticIdentityModel.Build(i);
            Assert.AreEqual("Commander name saved.", m.CardMessage);
            Assert.AreEqual(IdentityTone.Success, m.CardTone);
        }
    }
}
