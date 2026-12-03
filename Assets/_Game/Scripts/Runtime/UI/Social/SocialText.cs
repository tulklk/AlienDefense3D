using System;
using AlienDefense.Online.Social;
using AlienDefense.UI.MainMenu;
using UnityEngine;

namespace AlienDefense.UI.Social
{
    /// <summary>Wording, colours and number formats shared by every social screen. Codes come from the social layer; no
    /// server text ever reaches the player.</summary>
    public sealed class SocialText
    {
        public static readonly Color Online = new Color(0.45f, 1f, 0.55f, 1f);
        public static readonly Color Battle = new Color(1f, 0.83f, 0.36f, 1f);
        public static readonly Color Muted = new Color(0.66f, 0.76f, 0.88f, 1f);

        /// <summary>No trustworthy presence (hidden by the friend, never published or too old): dimmer than Offline, never shown as Offline.</summary>
        public static readonly Color Unknown = new Color(0.52f, 0.58f, 0.68f, 0.85f);
        public static readonly Color Error = new Color(1f, 0.6f, 0.55f, 1f);

        private readonly Func<string, string, string> _get;

        public SocialText(Func<string, string, string> localize)
        {
            _get = localize ?? ((key, fallback) => fallback);
        }

        public string T(string key, string fallback) => _get(key, fallback);

        public string F(string key, string fallback, params object[] args)
        {
            try
            {
                return string.Format(_get(key, fallback), args);
            }
            catch (FormatException)
            {
                return string.Format(fallback, args);
            }
        }

        public string ErrorFor(SocialErrorCode code, string reason = null)
        {
            switch (code)
            {
                case SocialErrorCode.None: return string.Empty;
                case SocialErrorCode.NetworkUnavailable: return T("social.err.network", "You're offline. Connect to the internet and try again.");
                case SocialErrorCode.AuthenticationRequired:
                case SocialErrorCode.SessionExpired: return T("social.err.session", "Connecting to the Galactic Network. Please try again in a moment.");
                case SocialErrorCode.PlayerNotFound: return T("social.err.notfound", "This commander is currently unavailable.");
                case SocialErrorCode.ProfileUnavailable: return T("social.err.profile", "This profile is currently unavailable.");
                case SocialErrorCode.InvalidSearchQuery: return T("social.err.query", "Enter at least 3 letters, or a full Friend Code.");
                case SocialErrorCode.AlreadyFriends: return T("social.err.already", "You are already friends.");
                case SocialErrorCode.RequestAlreadySent: return T("social.err.sent", "Friend request already sent.");
                case SocialErrorCode.RequestNotFound: return T("social.err.gone", "That request is no longer available.");
                case SocialErrorCode.FriendLimitReached:
                    return reason == "target_friend_limit" ? T("social.err.theirfull", "This commander's friend list is full.") : T("social.err.full", "Your friend list is full.");
                case SocialErrorCode.PendingRequestLimitReached:
                    return reason == "target_inbox_full"
                        ? T("social.err.theirinbox", "This commander can't receive more requests right now.")
                        : T("social.err.pending", "Too many requests are waiting. Cancel some first.");
                case SocialErrorCode.BlockLimitReached: return T("social.err.blocklimit", "Your block list is full.");
                case SocialErrorCode.RateLimited: return T("social.err.rate", "Too many requests. Try again later.");
                case SocialErrorCode.PrivacyRestricted: return T("social.err.privacy", "This commander isn't accepting friend requests.");
                case SocialErrorCode.SelfNotAllowed: return T("social.err.self", "That's you, Commander!");
                case SocialErrorCode.BlockedByYou: return T("social.err.youblocked", "You blocked this player. Unblock them first.");
                case SocialErrorCode.Busy: return T("social.err.busy", "Please wait...");
                case SocialErrorCode.OperationCancelled: return string.Empty;
                case SocialErrorCode.FeatureDisabled: return T("social.err.disabled", "Friends aren't available in this version.");
                case SocialErrorCode.GiftAlreadySent: return T("social.err.giftsent", "You already sent this friend a gift today.");
                case SocialErrorCode.GiftLimitReached:
                    return reason == "daily_send_limit" ? T("social.err.giftsendlimit", "You've sent all your gifts for today.")
                        : reason == "daily_energy_limit" ? T("social.err.giftenergylimit", "You've received the maximum gift energy for today.")
                        : T("social.err.giftclaimlimit", "You've claimed all your gifts for today.");
                case SocialErrorCode.EnergyFull: return T("social.err.energyfull", "Your energy is full. The gift stays in your inbox.");
                case SocialErrorCode.GiftEnergyServerManaged: return T("social.err.energyserver", "Gift energy can't be added to your online energy yet. Your gifts are kept.");
                case SocialErrorCode.NothingToClaim: return T("social.err.nothing", "Nothing to claim right now.");
                case SocialErrorCode.NotOwned: return T("social.err.notowned", "Not unlocked yet.");
                case SocialErrorCode.RecoveryRequired: return T("social.err.recovery", "Finishing earlier gifts. Try again in a moment.");
                default: return T("social.err.generic", "Unable to connect. Please try again.");
            }
        }

        public string Presence(SocialPresence p)
        {
            switch (p)
            {
                case SocialPresence.Online: return T("social.presence.online", "Online");
                case SocialPresence.InMenu: return T("social.presence.menu", "In Menu");
                case SocialPresence.InBattle: return T("social.presence.battle", "In Battle");
                case SocialPresence.Offline: return T("social.presence.offline", "Offline");
                default: return T("social.presence.unknown", "Status unknown");
            }
        }

        public static Color PresenceColor(SocialPresence p) => p == SocialPresence.InBattle ? Battle : IsOnline(p) ? Online : p == SocialPresence.Offline ? Muted : Unknown;

        public static bool IsOnline(SocialPresence p) => p == SocialPresence.Online || p == SocialPresence.InMenu || p == SocialPresence.InBattle;

        public string Level(int? level) => level.HasValue ? F("social.level", "Lv. {0}", level.Value) : T("social.level.none", "Lv. -");

        /// <summary>Full number in profiles ("12,580"); null = unavailable.</summary>
        public string Number(int? value) => value.HasValue ? value.Value.ToString("N0") : T("social.unavailable", "Unavailable");

        /// <summary>Compact number for list rows ("12.5K"); empty when unavailable.</summary>
        public static string Compact(int? value) => value.HasValue ? CurrencyFormatter.Format(value.Value) : string.Empty;

        /// <summary>Countdown: "2d 4h", "5h 12m", "12:04" (never negative).</summary>
        public static string Span(TimeSpan t)
        {
            if (t < TimeSpan.Zero) t = TimeSpan.Zero;
            if (t.TotalDays >= 1) return (int)t.TotalDays + "d " + t.Hours + "h";
            if (t.TotalHours >= 1) return (int)t.TotalHours + "h " + t.Minutes + "m";
            return t.Minutes.ToString("00") + ":" + t.Seconds.ToString("00");
        }
    }
}
