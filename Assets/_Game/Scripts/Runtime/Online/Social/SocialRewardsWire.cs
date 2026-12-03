using System;
using System.Collections.Generic;

namespace AlienDefense.Online.Social
{
    // Wire objects of the Social Phase 3 actions of galactic_social.js (gifts, gift_send, gift_claim, gift_ack, cosmetics,
    // equip, ranking). JsonUtility writes EVERY public field, so each payload holds exactly the fields the server expects
    // for that call (equip has one payload per item: an empty field would be read as a choice).

    [Serializable]
    internal sealed class GiftSendPayload
    {
        public List<string> targets = new List<string>();
        public bool all;
    }

    [Serializable]
    internal sealed class GiftClaimPayload
    {
        public List<string> giftIds = new List<string>();
        public bool all;

        /// <summary>Free room in the device's energy bar: it can only lower what the server lets through.</summary>
        public int capacity;
    }

    [Serializable]
    internal sealed class GiftAckPayload
    {
        public List<string> txIds = new List<string>();
    }

    [Serializable]
    internal sealed class EquipTitlePayload
    {
        public string title;
    }

    [Serializable]
    internal sealed class EquipFramePayload
    {
        public string frame;
    }

    [Serializable]
    internal sealed class EquipAvatarPayload
    {
        public string avatar;
    }

    [Serializable]
    internal sealed class EquipShowcasePayload
    {
        public List<string> showcase = new List<string>();
    }

    [Serializable]
    internal sealed class RankingPayload
    {
        public string category;
        public string period;
        public string scope;
        public int offset;
    }

    [Serializable]
    internal sealed class GiftDto
    {
        public string id;
        public string from;
        public string name;
        public int avatarId;
        public string frame;
        public int amount;
        public string status;
        public string createdAt;
        public string expiresAt;
        public string claimedAt;
    }

    [Serializable]
    internal sealed class GiftConfigDto
    {
        public int amount = 2;
        public int maxSend = 10;
        public int maxClaim = 10;
        public int maxEnergy = 20;
        public int expiresHours = 72;
        public int version = 1;
    }

    [Serializable]
    internal sealed class GiftTxDto
    {
        public string tx;
        public int amount;
        public List<string> gifts = new List<string>();
    }

    [Serializable]
    internal sealed class GiftStateDto
    {
        public string day;
        public string serverTime;
        public string resetsAt;
        public GiftConfigDto config = new GiftConfigDto();
        public int sent;
        public int claimed;
        public int energyToday;
        public List<string> sentTo = new List<string>();
        public List<string> eligible = new List<string>();
        public int claimable;
        public List<GiftDto> inbox = new List<GiftDto>();
        public List<GiftTxDto> pending = new List<GiftTxDto>();
        public int totalSent;
        public int totalClaimed;
    }

    [Serializable]
    internal sealed class GiftRefusalDto
    {
        public string id;
        public string reason;
    }

    [Serializable]
    internal sealed class GiftSendDto
    {
        public List<string> sent = new List<string>();
        public List<GiftRefusalDto> refused = new List<GiftRefusalDto>();
        public GiftStateDto state;
    }

    [Serializable]
    internal sealed class GiftClaimDto
    {
        public string tx;
        public int amount;
        public List<string> claimed = new List<string>();
        public GiftStateDto state;
    }

    [Serializable]
    internal sealed class GiftAckDto
    {
        public int acknowledged;
    }

    [Serializable]
    internal sealed class CosmeticStatsDto
    {
        public int zombies = -1;
        public int levelsCompleted = -1;
        public int level = -1;
        public int power = -1;
        public int victories = -1;
        public int friends = -1;
        public int giftsSent = -1;
        public int rank = -1;
    }

    [Serializable]
    internal sealed class EquippedDto
    {
        public string title;
        public string frame;
        public string avatar;
    }

    [Serializable]
    internal sealed class CosmeticsDto
    {
        public List<string> owned = new List<string>();
        public List<string> newly = new List<string>();
        public List<string> badges = new List<string>();
        public CosmeticStatsDto stats = new CosmeticStatsDto();
        public EquippedDto equipped = new EquippedDto();
        public List<string> showcase = new List<string>();
    }

    [Serializable]
    internal sealed class RankEntryDto
    {
        public int rank = -1;
        public long score = -1;
        public bool self;
        public bool hidden;
        public string displayName;
        public string handle;
        public string code;
        public string memberId;
        public int avatarId;
        public int level = -1;
        public string title;
        public string frame;
        public string state;
    }

    [Serializable]
    internal sealed class RankMeDto
    {
        public bool ranked;
        public bool known;
        public int rank = -1;
        public long score = -1;
        public int globalRank = -1;
    }

    [Serializable]
    internal sealed class RankingDto
    {
        public string category;
        public string period;
        public string scope;
        public List<RankEntryDto> entries = new List<RankEntryDto>();
        public int nextOffset = -1;
        public string serverTime;
        public string resetsAt;
        public RankMeDto me = new RankMeDto();
        public bool rewardsEnabled;
    }
}
