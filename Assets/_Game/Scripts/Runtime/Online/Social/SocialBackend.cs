using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Unity.Services.CloudCode;
using Unity.Services.Core;

namespace AlienDefense.Online.Social
{
    /// <summary>Answer of galactic_social.js. Every field the script returns must exist here: the Cloud Code SDK
    /// deserializes strictly (both sides are pinned by tests).</summary>
    [Serializable]
    public sealed class SocialAnswer
    {
        /// <summary>ok | rejected | error | disabled</summary>
        public string status;
        public string reason;
        public string dataJson;
    }

    public sealed class SocialBackendException : Exception
    {
        public SocialBackendException(SocialErrorCode code, float retryAfterSeconds = 0f, Exception inner = null) : base(code.ToString(), inner)
        {
            Code = code;
            RetryAfterSeconds = retryAfterSeconds;
        }

        public SocialErrorCode Code { get; }
        public float RetryAfterSeconds { get; }
    }

    /// <summary>Seam over the Cloud Code endpoint. The caller's identity is the access token of the signed-in player;
    /// no Player ID of the caller is ever sent. Throws SocialBackendException only.</summary>
    public interface ISocialBackend
    {
        Task<SocialAnswer> CallAsync(string action, string payloadJson);
    }

    public sealed class CloudCodeSocialBackend : ISocialBackend
    {
        public const string Endpoint = "galactic_social";

        public async Task<SocialAnswer> CallAsync(string action, string payloadJson)
        {
            try
            {
                return await CloudCodeService.Instance.CallEndpointAsync<SocialAnswer>(Endpoint,
                    new Dictionary<string, object> { { "action", action }, { "payloadJson", payloadJson ?? "{}" } });
            }
            catch (CloudCodeRateLimitedException e)
            {
                throw new SocialBackendException(SocialErrorCode.RateLimited, e.RetryAfter, e);
            }
            catch (CloudCodeException e)
            {
                throw new SocialBackendException(Map(e.Reason), 0f, e);
            }
            catch (RequestFailedException e)
            {
                throw new SocialBackendException(Map(e.ErrorCode), 0f, e);
            }
            catch (Exception e)
            {
                throw new SocialBackendException(SocialErrorCode.UnknownError, 0f, e);
            }
        }

        private static SocialErrorCode Map(CloudCodeExceptionReason reason)
        {
            switch (reason)
            {
                case CloudCodeExceptionReason.NoInternetConnection: return SocialErrorCode.NetworkUnavailable;
                case CloudCodeExceptionReason.Unauthorized: return SocialErrorCode.SessionExpired;
                case CloudCodeExceptionReason.AccessTokenMissing:
                case CloudCodeExceptionReason.PlayerIdMissing: return SocialErrorCode.AuthenticationRequired;
                case CloudCodeExceptionReason.TooManyRequests: return SocialErrorCode.RateLimited;
                default: return SocialErrorCode.ServiceUnavailable;
            }
        }

        private static SocialErrorCode Map(int errorCode)
        {
            switch (errorCode)
            {
                case CommonErrorCodes.TransportError:
                case CommonErrorCodes.Timeout: return SocialErrorCode.NetworkUnavailable;
                case CommonErrorCodes.TooManyRequests: return SocialErrorCode.RateLimited;
                case CommonErrorCodes.InvalidToken:
                case CommonErrorCodes.TokenExpired: return SocialErrorCode.SessionExpired;
                default: return SocialErrorCode.ServiceUnavailable;
            }
        }
    }

    // ------------------------------------------------------------------ wire objects (JsonUtility)

    [Serializable]
    internal sealed class EmptyPayload
    {
    }

    [Serializable]
    internal sealed class TargetPayload
    {
        public string target;
    }

    [Serializable]
    internal sealed class SearchPayload
    {
        public string query;
        public int offset;
    }

    [Serializable]
    internal sealed class CardsPayload
    {
        public List<string> targets = new List<string>();
    }

    [Serializable]
    internal sealed class PrivacyDto
    {
        public string requests;
        public bool searchable;
        public bool showOnline;
        public string visibility;
    }

    /// <summary>The ONLY data a client ever uploads for its public profile. -1 = unavailable. The server refuses any other
    /// field and reads the public handle itself.</summary>
    [Serializable]
    public sealed class SocialSnapshot
    {
        public string session;
        public int seq;
        public int avatarId;

        /// <summary>Accented spelling of the public handle; empty = use the handle.</summary>
        public string displayName = string.Empty;
        public int level = -1;
        public int power = -1;
        public int highestLevel = -1;
        public int levelsCompleted = -1;
        public int victories = -1;
        public int zombies = -1;
        public int achievements = -1;
    }

    [Serializable]
    internal sealed class CardDto
    {
        public string memberId;
        public string code;
        public string displayName;
        public string handle;
        public int avatarId;
        public string state;
        public bool profileAvailable;
        public int level = -1;
        public int power = -1;
        public int highestLevel = -1;
        public int levelsCompleted = -1;
        public int victories = -1;
        public int zombies = -1;
        public int achievements = -1;
        public bool showOnline;
        public string updatedAt;
        public string title;
        public string frame;
        public List<string> showcase = new List<string>();
    }

    [Serializable]
    internal sealed class LimitsDto
    {
        public int maxFriends;
        public int maxOutgoing;
        public int maxIncoming;
        public int maxBlocks;
        public int requestsPerHour;
        public int requestsPerDay;
        public int pageSize;
        public int minName;
    }

    [Serializable]
    internal sealed class OwnDto
    {
        public CardDto me;
        public PrivacyDto privacy;
        public string createdAt;
        public LimitsDto limits;
    }

    [Serializable]
    internal sealed class SearchDto
    {
        public List<CardDto> results = new List<CardDto>();
        public int nextOffset = -1;
        public string kind;
    }

    [Serializable]
    internal sealed class SocialClanDto
    {
        public string name;
        public string tag;
        public string emblem;
        public string role;
    }

    [Serializable]
    internal sealed class ProfileDto
    {
        public CardDto card;
        public SocialClanDto clan = new SocialClanDto();
        public int campaignScore = -1;
        public int leaderboardRank = -1;
        public int friendCount = -1;
    }

    [Serializable]
    internal sealed class StateDto
    {
        public string state;
    }

    [Serializable]
    internal sealed class CardsDto
    {
        public List<CardDto> cards = new List<CardDto>();
    }

    internal static class SocialWire
    {
        public static SocialErrorCode Error(string status, string reason)
        {
            if (status == "ok") return SocialErrorCode.None;
            if (status == "disabled") return SocialErrorCode.FeatureDisabled;
            switch (reason)
            {
                case "unauthenticated": return SocialErrorCode.AuthenticationRequired;
                case "environment_not_enabled": return SocialErrorCode.FeatureDisabled;
                case "player_unavailable": return SocialErrorCode.PlayerNotFound;
                case "invalid_query":
                case "query_too_short": return SocialErrorCode.InvalidSearchQuery;
                case "already_friends": return SocialErrorCode.AlreadyFriends;
                case "request_already_sent": return SocialErrorCode.RequestAlreadySent;
                case "request_not_found":
                case "not_friends":
                case "not_blocked": return SocialErrorCode.RequestNotFound;
                case "friend_limit":
                case "target_friend_limit": return SocialErrorCode.FriendLimitReached;
                case "pending_limit":
                case "target_inbox_full": return SocialErrorCode.PendingRequestLimitReached;
                case "block_limit": return SocialErrorCode.BlockLimitReached;
                case "rate_limited":
                case "request_rate_limited": return SocialErrorCode.RateLimited;
                case "privacy_restricted": return SocialErrorCode.PrivacyRestricted;
                case "self": return SocialErrorCode.SelfNotAllowed;
                case "blocked_by_you": return SocialErrorCode.BlockedByYou;
                case "profile_required":
                case "name_unavailable": return SocialErrorCode.ProfileUnavailable;
                case "conflict":
                case "not_configured":
                case "delivery_pending":
                case "service_unavailable": return SocialErrorCode.ServiceUnavailable;
                case "already_sent": return SocialErrorCode.GiftAlreadySent;
                case "daily_send_limit":
                case "daily_claim_limit":
                case "daily_energy_limit": return SocialErrorCode.GiftLimitReached;
                case "energy_full": return SocialErrorCode.EnergyFull;
                case "nothing_to_claim":
                case "nothing_to_send":
                case "already_claimed_or_expired": return SocialErrorCode.NothingToClaim;
                case "not_owned":
                case "not_unlocked": return SocialErrorCode.NotOwned;
                case "recovery_required": return SocialErrorCode.RecoveryRequired;
                case "unsupported_board": return SocialErrorCode.InvalidSearchQuery;
                case "invalid_target":
                case "invalid_gift":
                case "invalid_capacity":
                case "invalid_transaction":
                case "invalid_equip":
                case "invalid_cosmetic": return SocialErrorCode.InvalidRequest;
                case "wallet_not_trusted": return SocialErrorCode.FeatureDisabled; // no trusted server wallet: purchases stay off online
                default: return SocialErrorCode.UnknownError;
            }
        }

        public static RelationshipState State(string state)
        {
            switch (state)
            {
                case "self": return RelationshipState.Self;
                case "none": return RelationshipState.None;
                case "outgoing": return RelationshipState.OutgoingPending;
                case "incoming": return RelationshipState.IncomingPending;
                case "friends": return RelationshipState.Friends;
                case "blocked": return RelationshipState.Blocked;
                default: return RelationshipState.Unknown;
            }
        }

        public static DateTime? Time(string iso) =>
            DateTime.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out DateTime t) ? t : (DateTime?)null;

        public static PublicProfile Profile(CardDto c, DateTime nowUtc)
        {
            if (c == null) return null;
            return new PublicProfile
            {
                MemberId = string.IsNullOrEmpty(c.memberId) ? null : c.memberId,
                FriendCode = c.code ?? string.Empty,
                DisplayName = string.IsNullOrEmpty(c.displayName) ? "Commander" : c.displayName,
                Handle = c.handle ?? string.Empty,
                AvatarId = c.avatarId,
                Relationship = State(c.state),
                HasDetails = c.profileAvailable,
                Level = Stat(c.level),
                Power = Stat(c.power),
                HighestLevel = Stat(c.highestLevel),
                LevelsCompleted = Stat(c.levelsCompleted),
                Victories = Stat(c.victories),
                ZombiesDefeated = Stat(c.zombies),
                Achievements = Stat(c.achievements),
                SharesPresence = c.showOnline,
                UpdatedUtc = Time(c.updatedAt),
                FetchedUtc = nowUtc,
                Title = CosmeticCatalog.Find(c.title) != null ? c.title : string.Empty,
                Frame = CosmeticCatalog.Find(c.frame) != null ? c.frame : CosmeticCatalog.DefaultFrame,
                Showcase = Showcase(c.showcase)
            };
        }

        public static SocialPrivacy Privacy(PrivacyDto d) => d == null ? null : new SocialPrivacy(
            d.requests == "nobody" ? RequestPolicy.Nobody : RequestPolicy.Everyone, d.searchable, d.showOnline,
            d.visibility == "private" ? ProfileVisibility.Private : d.visibility == "friends" ? ProfileVisibility.Friends : ProfileVisibility.Everyone);

        public static PrivacyDto Privacy(SocialPrivacy p) => new PrivacyDto
        {
            requests = p.Requests == RequestPolicy.Nobody ? "nobody" : "everyone",
            searchable = p.Searchable,
            showOnline = p.ShowOnline,
            visibility = p.Visibility == ProfileVisibility.Private ? "private" : p.Visibility == ProfileVisibility.Friends ? "friends" : "everyone"
        };

        public static SocialLimits Limits(LimitsDto d) => d == null ? null : new SocialLimits
        {
            MaxFriends = d.maxFriends, MaxOutgoing = d.maxOutgoing, MaxIncoming = d.maxIncoming, MaxBlocks = d.maxBlocks,
            RequestsPerHour = d.requestsPerHour, RequestsPerDay = d.requestsPerDay, PageSize = d.pageSize, MinName = d.minName
        };

        public static int? Stat(int value) => value < 0 ? (int?)null : value;

        private static IReadOnlyList<string> Showcase(List<string> ids)
        {
            if (ids == null || ids.Count == 0) return Array.Empty<string>();
            var list = new List<string>(CosmeticCatalog.ShowcaseSize);
            foreach (string id in ids)
            {
                if (CosmeticCatalog.IsShowcaseBadge(id) && !list.Contains(id) && list.Count < CosmeticCatalog.ShowcaseSize) list.Add(id);
            }

            return list;
        }
    }
}
