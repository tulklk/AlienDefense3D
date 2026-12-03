using System;
using System.Globalization;
using System.Threading.Tasks;
using AlienDefense.Online.Authentication;
using AlienDefense.Save;

namespace AlienDefense.Online.Identity
{
    /// <summary>Result of the Edit Name / Use Google Name flows, ready for the UI (English copy).</summary>
    public readonly struct NameEditOutcome
    {
        public NameEditOutcome(bool saved, string error, string notice, bool askPublic = false, bool publicPending = false)
        {
            Saved = saved;
            Error = error;
            Notice = notice;
            AskPublic = askPublic;
            PublicPending = publicPending;
        }

        /// <summary>The private name was saved but the Leaderboard name could not follow (offline, refused, no letters).</summary>
        public bool PublicPending { get; }

        /// <summary>The private Commander name on this device changed.</summary>
        public bool Saved { get; }

        /// <summary>Shown inside the popup (the popup stays open).</summary>
        public string Error { get; }

        /// <summary>One line for the screen after the popup closed.</summary>
        public string Notice { get; }

        /// <summary>The Google name was applied privately: ask "Use this name publicly?" next.</summary>
        public bool AskPublic { get; }
    }

    /// <summary>GALACTIC IDENTITY 10 name rules for the UI, shared by Galactic Identity and the Player Profile:
    ///   Save      -> the PRIVATE name (Unicode, 3..24) is stored for this account at once; its public, Unity-Player-Name-safe
    ///                form ("Trần Nova" -> "TranNova") is published when online - the popup says the public name appears on
    ///                the Leaderboard, so typing a name and pressing Save is the consent for that name.
    ///   Use Google Name -> the Google name stays PRIVATE until the player answers "Use this name publicly?".
    /// A failed publish never undoes the private name; it says what happened instead.</summary>
    public static class CommanderNameEditFlow
    {
        public static int CountCharacters(string text) => string.IsNullOrEmpty(text) ? 0 : new StringInfo(text).LengthInTextElements;

        public static string CounterText(string text) => CountCharacters(text) + "/" + CommanderNameText.PrivateMaxLength;

        public static async Task<NameEditOutcome> SaveAsync(PlayerDisplayNameService names, string raw, bool generatedGuestName)
        {
            if (names == null) return new NameEditOutcome(false, "Names are not available right now.", null);
            if (names.IsRenaming) return new NameEditOutcome(false, "A name change is already in progress.", null);
            string error;
            bool ok = generatedGuestName ? names.SetGeneratedGuestName(raw, out error) : names.SetCustomPrivateName(raw, out error);
            if (!ok) return new NameEditOutcome(false, string.IsNullOrEmpty(error) ? "That name cannot be used." : error, null);
            return await PublishAsync(names);
        }

        /// <summary>Publishes the public form of the current private name (when it differs from the published one).</summary>
        public static async Task<NameEditOutcome> PublishAsync(PlayerDisplayNameService names)
        {
            string candidate = CommanderNameText.PublicCandidate(names.CommanderName);
            if (candidate == null)
            {
                return new NameEditOutcome(true, null, "Name saved. It has no letters the Leaderboard can show, so your public name stays the same.", publicPending: true);
            }

            if (string.Equals(candidate, names.PublishedBaseName, StringComparison.Ordinal)) return new NameEditOutcome(true, null, "Commander name saved.");
            if (!names.CanPublishName) return new NameEditOutcome(true, null, "Name saved on this device. Connect to update your Leaderboard name.", publicPending: true);

            NameChangeResult r = await names.ResolvePublicNameAsync(PublicNameConsent.EditedName, candidate);
            if (r.Succeeded) return new NameEditOutcome(true, null, "Commander name updated! Leaderboard name: " + candidate);
            return new NameEditOutcome(true, null, "Name saved. Leaderboard name not changed: " + r.Message, publicPending: true);
        }

        /// <summary>"Use Google Name": the stored Google name of THIS account, or - when none is stored yet - a fresh
        /// Google profile read that must prove (token subject) it is the linked Google account.</summary>
        public static async Task<NameEditOutcome> UseGoogleNameAsync(PlayerDisplayNameService names, PlayerProfileService profile, IPlayerAccountSwitcher switcher)
        {
            if (names == null || profile == null) return new NameEditOutcome(false, "Names are not available right now.", null);
            if (!string.IsNullOrEmpty(profile.GoogleDisplayName) && names.UseStoredGoogleName())
                return new NameEditOutcome(true, null, "Google name applied.", askPublic: names.GooglePublicCandidate != null);

            if (switcher == null) return new NameEditOutcome(false, "Google profile is not available in this build.", null);
            ProviderProfileResult result = await switcher.RefreshProviderProfileAsync(AuthProviderKeys.Google);
            switch (result.Status)
            {
                case ProviderProfileStatus.Refreshed:
                    // the identity event already applied the name (explicit request); the stored name is the fallback
                    if (profile.NameSource != CommanderNameSource.Google) names.UseStoredGoogleName();

                    return profile.NameSource == CommanderNameSource.Google
                        ? new NameEditOutcome(true, null, "Google name applied.", askPublic: names.GooglePublicCandidate != null)
                        : new NameEditOutcome(false, "Your Google account has no usable name. Type a name instead.", null);
                case ProviderProfileStatus.WrongAccount:
                    return new NameEditOutcome(false, "That Google account is not the one linked to this Commander. Nothing was changed.", null);
                case ProviderProfileStatus.CannotVerify:
                    return new NameEditOutcome(false, "The Google account could not be verified. Nothing was changed.", null);
                case ProviderProfileStatus.Cancelled:
                    return new NameEditOutcome(false, "Cancelled. Nothing was changed.", null);
                case ProviderProfileStatus.NotLinked:
                    return new NameEditOutcome(false, "Connect Google first to use your Google name.", null);
                case ProviderProfileStatus.NetworkError:
                case ProviderProfileStatus.NotSignedIn:
                    return new NameEditOutcome(false, "Check your connection, then try again.", null);
                case ProviderProfileStatus.Busy:
                    return new NameEditOutcome(false, "Please wait - another account action is running.", null);
                default:
                    return new NameEditOutcome(false, "Google did not return your name. Nothing was changed.", null);
            }
        }
    }
}
