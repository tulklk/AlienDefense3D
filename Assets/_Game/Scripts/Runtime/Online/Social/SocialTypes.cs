using System;
using System.Collections.Generic;

namespace AlienDefense.Online.Social
{
    /// <summary>Structured outcome of every social operation. The UI decides the wording; raw server text never leaves the
    /// social layer.</summary>
    public enum SocialErrorCode
    {
        None,
        AuthenticationRequired,
        SessionExpired,

        /// <summary>Unknown player - or a player who blocked the caller: on purpose the same answer.</summary>
        PlayerNotFound,
        ProfileUnavailable,
        InvalidSearchQuery,
        AlreadyFriends,
        RequestAlreadySent,
        RequestNotFound,
        FriendLimitReached,
        PendingRequestLimitReached,
        RateLimited,
        PrivacyRestricted,
        NetworkUnavailable,
        ServiceUnavailable,
        OperationCancelled,
        UnknownError,
        SelfNotAllowed,

        /// <summary>The caller blocked this player: unblock first.</summary>
        BlockedByYou,
        BlockLimitReached,

        /// <summary>The same operation on the same player is still running.</summary>
        Busy,

        /// <summary>Social is switched off for this build's environment (production until the owner approves).</summary>
        FeatureDisabled,

        // ---- Social Phase 3 (appended: values above never change)
        /// <summary>A gift to this friend was already sent today (UTC).</summary>
        GiftAlreadySent,

        /// <summary>Today's gift limit (sends, claims or energy) is reached.</summary>
        GiftLimitReached,

        /// <summary>The energy bar has no room for a whole gift: the gift stays in the inbox.</summary>
        EnergyFull,

        /// <summary>The play energy is server-managed (server wallet): a device-side gift cannot be added to it yet. The gift
        /// stays in the inbox (never lost, never added twice).</summary>
        GiftEnergyServerManaged,

        NothingToClaim,

        /// <summary>A title, frame or achievement the server does not confirm.</summary>
        NotOwned,

        /// <summary>Earlier claims are not confirmed yet: open the gifts again so they are added first.</summary>
        RecoveryRequired,

        /// <summary>The server refused malformed input (invalid gift / target / capacity / transaction / equip ids). FinalQA BUG-001.</summary>
        InvalidRequest
    }

    public enum RelationshipState
    {
        /// <summary>The lists are not loaded: never treated as "not friends".</summary>
        Unknown,
        None,
        Self,
        OutgoingPending,
        IncomingPending,
        Friends,
        Blocked
    }

    public enum SocialAction
    {
        Send,
        Accept,
        Decline,
        Cancel,
        Remove,
        Block,
        Unblock
    }

    public enum RequestPolicy
    {
        Everyone,
        Nobody
    }

    public enum ProfileVisibility
    {
        Everyone,
        Friends,
        Private
    }

    public enum SocialPresence
    {
        /// <summary>No trustworthy information (never published, hidden, or the last heartbeat is too old).</summary>
        Unknown,
        Offline,
        Online,
        InMenu,
        InBattle
    }

    public enum SocialServiceState
    {
        Disabled,
        SignedOut,
        Connecting,
        Ready,

        /// <summary>Signed in but the social backend is not reachable: cached data only, flagged stale.</summary>
        Offline,
        Failed
    }

    public readonly struct SocialResult
    {
        public SocialResult(SocialErrorCode error, string reason = null)
        {
            Error = error;
            Reason = reason;
        }

        public SocialErrorCode Error { get; }

        /// <summary>Server reason key (diagnostics / finer wording); never free text from another player.</summary>
        public string Reason { get; }
        public bool Succeeded => Error == SocialErrorCode.None;
    }

    public readonly struct SocialResult<T>
    {
        public SocialResult(T value, string reason = null, bool stale = false)
        {
            Value = value;
            Error = SocialErrorCode.None;
            Reason = reason;
            IsStale = stale;
        }

        public SocialResult(SocialErrorCode error, string reason = null)
        {
            Value = default;
            Error = error;
            Reason = reason;
            IsStale = false;
        }

        public T Value { get; }
        public SocialErrorCode Error { get; }
        public string Reason { get; }

        /// <summary>The value comes from the cache because the backend could not be asked.</summary>
        public bool IsStale { get; }
        public bool Succeeded => Error == SocialErrorCode.None;
        public SocialResult WithoutValue => new SocialResult(Error, Reason);
    }

    /// <summary>Owner-controlled privacy (stored and enforced on the server).</summary>
    public sealed class SocialPrivacy
    {
        public SocialPrivacy(RequestPolicy requests, bool searchable, bool showOnline, ProfileVisibility visibility)
        {
            Requests = requests;
            Searchable = searchable;
            ShowOnline = showOnline;
            Visibility = visibility;
        }

        public RequestPolicy Requests { get; }
        public bool Searchable { get; }

        /// <summary>Friends only ever see presence; false = nobody does.</summary>
        public bool ShowOnline { get; }
        public ProfileVisibility Visibility { get; }
    }

    /// <summary>Service limits reported by the backend (Unity Friends: 50 friends / 10 outgoing / 10 incoming / 10 blocks).</summary>
    public sealed class SocialLimits
    {
        public int MaxFriends;
        public int MaxOutgoing;
        public int MaxIncoming;
        public int MaxBlocks;
        public int RequestsPerHour;
        public int RequestsPerDay;
        public int PageSize;
        public int MinName;
    }

    /// <summary>What other players may see. Statistics are null when they are unavailable or private - never 0.
    /// Contains no account, device, purchase, currency, inventory or save data by construction.</summary>
    public sealed class PublicProfile
    {
        /// <summary>Only known for people the caller has a relationship with; never shown.</summary>
        public string MemberId;
        public string FriendCode;

        /// <summary>Public name. The server only returns safe names; still shown through CommanderNamePolicy.</summary>
        public string DisplayName;

        /// <summary>"Name#12345" - unique; tells equal names apart. Empty when the name is not shown.</summary>
        public string Handle;
        public int AvatarId;
        public RelationshipState Relationship;

        /// <summary>False = the owner hides the statistics (or none exist): show name and avatar only.</summary>
        public bool HasDetails;
        public int? Level;
        public int? Power;
        public int? HighestLevel;
        public int? LevelsCompleted;
        public int? Victories;
        public int? ZombiesDefeated;
        public int? Achievements;

        /// <summary>Server-checked leaderboard data; null = unranked or hidden.</summary>
        public int? CampaignScore;
        public int? CampaignRank;

        /// <summary>How many friends (never who); null = hidden or not loaded.</summary>
        public int? FriendCount;

        /// <summary>Equipped title id (CosmeticCatalog); empty = none. Public even when the statistics are private.</summary>
        public string Title = string.Empty;

        /// <summary>Equipped avatar frame id (CosmeticCatalog).</summary>
        public string Frame = string.Empty;

        /// <summary>Phase 5: clan badge ("[TAG] Name", role) - empty when not in a clan.</summary>
        public string ClanName = string.Empty;
        public string ClanTag = string.Empty;
        public string ClanRole = string.Empty;

        /// <summary>Pinned, server-verified achievement ids (follows the statistics visibility).</summary>
        public IReadOnlyList<string> Showcase = Array.Empty<string>();
        public bool SharesPresence;
        public DateTime? UpdatedUtc;

        /// <summary>Device time (UTC) the data was received, and whether it is older than the cache allows.</summary>
        /// <summary>Loaded through the profile request (includes the server-checked score), not just a list card.</summary>
        public bool IsComplete;
        public DateTime FetchedUtc;
        public bool IsStale;

        /// <summary>Discriminator of the handle ("12345"), or empty.</summary>
        public string Tag
        {
            get
            {
                int i = Handle != null ? Handle.LastIndexOf('#') : -1;
                return i >= 0 ? Handle.Substring(i + 1) : string.Empty;
            }
        }
    }

    /// <summary>One person in a relationship list. Profile may be null until its card has been loaded.</summary>
    public sealed class SocialPerson
    {
        public string MemberId;
        public string Name;

        /// <summary>False = only the neutral fallback name is known yet.</summary>
        public bool HasName;
        public string Tag;
        public RelationshipState State;
        public SocialPresence Presence;
        public PublicProfile Profile;
    }

    /// <summary>Explicit relationship state machine: which actions exist in which state, and where they lead. The server
    /// enforces the same rules; this is for the buttons and for refusing impossible calls early.</summary>
    public static class RelationshipRules
    {
        private static readonly Dictionary<RelationshipState, SocialAction[]> Allowed = new Dictionary<RelationshipState, SocialAction[]>
        {
            { RelationshipState.Unknown, Array.Empty<SocialAction>() },
            { RelationshipState.Self, Array.Empty<SocialAction>() },
            { RelationshipState.None, new[] { SocialAction.Send, SocialAction.Block } },
            { RelationshipState.OutgoingPending, new[] { SocialAction.Cancel, SocialAction.Block } },
            { RelationshipState.IncomingPending, new[] { SocialAction.Accept, SocialAction.Decline, SocialAction.Block } },
            { RelationshipState.Friends, new[] { SocialAction.Remove, SocialAction.Block } },
            { RelationshipState.Blocked, new[] { SocialAction.Unblock } },
        };

        public static IReadOnlyList<SocialAction> ActionsIn(RelationshipState state) => Allowed[state];

        public static bool IsAllowed(RelationshipState state, SocialAction action) => Array.IndexOf(Allowed[state], action) >= 0;

        /// <summary>State after a confirmed action. Sending to somebody who already asked is an acceptance.</summary>
        public static RelationshipState After(SocialAction action)
        {
            switch (action)
            {
                case SocialAction.Send: return RelationshipState.OutgoingPending;
                case SocialAction.Accept: return RelationshipState.Friends;
                case SocialAction.Block: return RelationshipState.Blocked;
                default: return RelationshipState.None;
            }
        }

        /// <summary>Why an action makes no sense in a KNOWN state; None = ask the server.</summary>
        public static SocialErrorCode Refusal(RelationshipState state, SocialAction action)
        {
            if (state == RelationshipState.Unknown || IsAllowed(state, action)) return SocialErrorCode.None;
            if (state == RelationshipState.Self) return SocialErrorCode.SelfNotAllowed;
            switch (action)
            {
                case SocialAction.Send:
                    return state == RelationshipState.Friends ? SocialErrorCode.AlreadyFriends
                        : state == RelationshipState.OutgoingPending ? SocialErrorCode.RequestAlreadySent
                        : state == RelationshipState.Blocked ? SocialErrorCode.BlockedByYou
                        : SocialErrorCode.None; // incoming: reciprocal request, the server accepts it
                case SocialAction.Accept:
                    return state == RelationshipState.Friends ? SocialErrorCode.AlreadyFriends : SocialErrorCode.RequestNotFound;
                case SocialAction.Block:
                    return SocialErrorCode.None; // idempotent on the server
                default:
                    return SocialErrorCode.RequestNotFound;
            }
        }
    }

    /// <summary>Social Phase 1 switch per UGS environment - the same pattern as AccountFeatureGates.
    /// development: on. production: OFF until the owner approves the deployment of galactic_social, its indexes and the
    /// Access Control statements (Backend/UGS/SOCIAL_PHASE1.md); the game then behaves exactly as before.</summary>
    public static class SocialFeatureGates
    {
        public static bool IsEnabledFor(string environment) => environment == UgsEnvironment.Development;

        /// <summary>Phase 3 Friend Energy Gifts (server: galactic_social "gifts" actions). Same rollout as Social.</summary>
        public static bool GiftsEnabledFor(string environment) => IsEnabledFor(environment);

        /// <summary>Phase 3 titles / avatar frames / achievement showcase.</summary>
        public static bool CosmeticsEnabledFor(string environment) => IsEnabledFor(environment);

        /// <summary>Phase 3 Combat Power / Zombie Slayer rankings (boards exist on development only).</summary>
        public static bool RankingsEnabledFor(string environment) => IsEnabledFor(environment);

        /// <summary>Weekly / monthly reward settlement of the new boards: OFF everywhere until the owner approves rewards
        /// (mirrors CONFIG.rankRewardsEnabled of galactic_social.js).</summary>
        public const bool RankRewardsEnabled = false;
    }
}
