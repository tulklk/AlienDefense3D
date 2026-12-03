using System;
using System.Collections.Generic;

namespace AlienDefense.LiveOps
{
    // Wire classes of Cloud Code galactic_clans + galactic_arena (Phase 5). JsonUtility: answer fields that are missing here are simply
    // ignored; every field listed here exists in the script answers (Backend/UGS/CloudCode/tests/galactic_phase5_wire.test.js).

    [Serializable]
    public sealed class ClanSummaryDto
    {
        public string clanId;
        public string name;
        public string tag;
        public string emblem;
        public string desc;
        public string announcement;
        public int level;
        public int xp;
        public int nextLevelXp;
        public int members;
        public int cap;
        public string policy;
        public int minLevel;
        public long createdAt;
        public bool full;
    }

    [Serializable]
    public sealed class ClanMemberDto
    {
        public string @ref;
        public string role;
        public long joinedAt;
        public int weekXp;
        public int totalXp;
        public int bossUnits;
        public bool self;
        public string name;
        public int avatarId;
        public string title;
        public string frame;
        public int level;
        public int power;
    }

    [Serializable]
    public sealed class ClanApplicationDto
    {
        public string @ref;
        public string name;
        public int level;
        public long at;
    }

    [Serializable]
    public sealed class ClanMissionDto
    {
        public string id;
        public string obj;
        public int progress;
        public List<int> targets = new List<int>();
        public List<RewardDto> rewards = new List<RewardDto>();
        public List<bool> claimed = new List<bool>();
        public bool eligible;
    }

    [Serializable]
    public sealed class ClanBossMilestoneDto
    {
        public int pct;
        public int units;
        public int coins;
        public int gems;
        public int xp;
    }

    [Serializable]
    public sealed class ClanBossTopDto
    {
        public string @ref;
        public int units;
        public bool self;
    }

    [Serializable]
    public sealed class ClanBossDto
    {
        public string modeId;
        public int max;
        public int hp;
        public int progressPct;
        public bool done;
        public int myUnits;
        public int attemptsLeft;
        public int attemptsPerDay;
        public long endsAt;
        public List<ClanBossMilestoneDto> shared = new List<ClanBossMilestoneDto>();
        public List<ClanBossMilestoneDto> personal = new List<ClanBossMilestoneDto>();
        public List<string> claimed = new List<string>();
        public List<ClanBossTopDto> top = new List<ClanBossTopDto>();
    }

    [Serializable]
    public sealed class ClanInvitationDto
    {
        public string clanId;
        public string name;
        public string tag;
        public string emblem;
        public long at;
    }

    [Serializable]
    public sealed class ClanStateDto
    {
        public bool hasClan;
        public bool joining;
        public ClanSummaryDto clan = new ClanSummaryDto();
        public string role;
        public List<ClanMemberDto> members = new List<ClanMemberDto>();
        public List<ClanApplicationDto> applications = new List<ClanApplicationDto>();
        public List<ClanMissionDto> missions = new List<ClanMissionDto>();
        public ClanBossDto boss = new ClanBossDto();
        public long weekEndsAt;
        public bool shopEnabled;
        public List<GrantDto> pending = new List<GrantDto>();
        public List<ClanInvitationDto> invitations = new List<ClanInvitationDto>();
        public long serverNow;
    }

    [Serializable]
    public sealed class ClanSearchDto
    {
        public List<ClanSummaryDto> results = new List<ClanSummaryDto>();
        public int nextOffset;
        public string kind;
    }

    [Serializable]
    public sealed class ClanRankRowDto
    {
        public int rank;
        public string clanId;
        public string name;
        public string tag;
        public string emblem;
        public int level;
        public int members;
        public int score;
    }

    [Serializable]
    public sealed class ClanRankingsDto
    {
        public string kind;
        public List<ClanRankRowDto> rows = new List<ClanRankRowDto>();
        public int nextOffset;
        public string myClanId;
        public long resetsAt;
        public long serverNow;
    }

    [Serializable]
    public sealed class ClanGrantDto
    {
        public GrantDto grant;
        public List<GrantDto> pending = new List<GrantDto>();
    }

    [Serializable]
    public sealed class ClanBossResultDto
    {
        public string sid;
        public int units;
        public int progressPct;
        public bool bossDefeated;
        public string rejected;
    }

    [Serializable]
    public sealed class ClanBossFinishDto
    {
        public ClanBossResultDto result;
    }

    [Serializable]
    public sealed class ModeTicketDto
    {
        public string sessionId;
        public string modeId;
        public int kind;
        public long startedAt;
        public long expiresAt;
        public int seed;
        public string difficulty;
        public int timeLimitSec;
        public int targetWaves;
        public int energyCost;
        public string map;
        public List<ArenaTowerDto> towers = new List<ArenaTowerDto>();
        public int target;
        public bool ranked;
        public string opponentKind;
    }

    [Serializable]
    public sealed class ModeTicketAnswerDto
    {
        public ModeTicketDto ticket;
        public long serverNow;
    }

    // ---- arena

    [Serializable]
    public sealed class ArenaTowerDto
    {
        public string id;
        public int lvl;
    }

    [Serializable]
    public sealed class ArenaDefenseDto
    {
        public string id;
        public string map;
        public List<ArenaTowerDto> towers = new List<ArenaTowerDto>();
        public int target;
        public long updatedAt;
    }

    [Serializable]
    public sealed class ArenaDivisionDto
    {
        public string id;
        public string name;
        public int min;
    }

    [Serializable]
    public sealed class ArenaHistoryDto
    {
        public long at;
        public string kind;
        public int score;
        public int target;
        public bool won;
        public int delta;
    }

    [Serializable]
    public sealed class ArenaStateDto
    {
        public bool hasDefense;
        public ArenaDefenseDto defense = new ArenaDefenseDto();
        public int rating;
        public ArenaDivisionDto division = new ArenaDivisionDto();
        public int best;
        public int attemptsLeft;
        public int attemptsPerDay;
        public bool rankedEnabled;
        public List<ArenaHistoryDto> history = new List<ArenaHistoryDto>();
        public long serverNow;
        public List<string> approvedTowers = new List<string>();
        public List<string> maps = new List<string>();
        public int maxTowers;
    }

    [Serializable]
    public sealed class ArenaOpponentDto
    {
        public string token;
        public bool ai;
        public string name;
        public int avatarId;
        public string frame;
        public string title;
        public int level;
        public int rating;
        public string division;
        public string map;
        public List<ArenaTowerDto> towers = new List<ArenaTowerDto>();
        public int target;
    }

    [Serializable]
    public sealed class ArenaOpponentsDto
    {
        public List<ArenaOpponentDto> opponents = new List<ArenaOpponentDto>();
        public List<ArenaOpponentDto> ai = new List<ArenaOpponentDto>();
        public bool rankedEnabled;
        public bool insufficient;
        public long serverNow;
    }

    [Serializable]
    public sealed class ArenaResultDto
    {
        public string sid;
        public string kind;
        public int score;
        public int target;
        public bool won;
        public int ratingDelta;
        public int rating;
        public string division;
        public string rejected;
    }

    [Serializable]
    public sealed class ArenaFinishDto
    {
        public ArenaResultDto result;
    }

    // ---- season / battle pass

    [Serializable]
    public sealed class PassTierDto
    {
        public int tier;
        public int xp;
        public RewardDto free = new RewardDto();
        public RewardDto premium = new RewardDto();
        public bool freeClaimed;
        public bool premiumClaimed;
    }

    [Serializable]
    public sealed class SeasonDto
    {
        public string id;
        public string name;
        public long startsAt;
        public long endsAt;
        public long claimDeadline;
        /// <summary>upcoming | active | claimable | archived | disabled</summary>
        public string state;
        public int xp;
        public int tier;
        public int tiers;
        public int nextTierXp;
        public int tierStartXp;
        public bool premiumEnabled;
        public bool premiumOwned;
        public List<PassTierDto> track = new List<PassTierDto>();
    }

    [Serializable]
    public sealed class SeasonStateDto
    {
        public List<SeasonDto> seasons = new List<SeasonDto>();
        public List<GrantDto> pending = new List<GrantDto>();
        public List<string> sources = new List<string>();
        public long serverNow;
    }

    [Serializable]
    public sealed class PassClaimDto
    {
        public GrantDto grant;
        public List<GrantDto> pending = new List<GrantDto>();
        public List<int> claimedTiers = new List<int>();
        public bool partial;
    }

    // ---- requests

    [Serializable] public sealed class ClanCreateRequest { public string name; public string tag; public string emblem; public string desc; public string policy; public int minLevel; }
    [Serializable] public sealed class ClanIdRequest { public string clanId; }
    [Serializable] public sealed class ClanSearchRequest { public string query; public int offset; public string policy; public bool hasSpace; public int maxMinLevel; }
    [Serializable] public sealed class ClanRefRequest { public string @ref; public string confirm; }
    [Serializable] public sealed class ClanInviteRequest { public string friendId; }
    [Serializable] public sealed class ClanSettingsRequest { public string emblem; public string desc; public string announcement; public string policy; public int minLevel; }
    [Serializable] public sealed class ConfirmRequest { public string confirm; }
    [Serializable] public sealed class ContributeRequest { public List<string> sessionIds = new List<string>(); }
    [Serializable] public sealed class ClanMissionClaimRequest { public string missionId; public int tier; }
    [Serializable] public sealed class ClanBossClaimRequest { public string kind; public int index; }
    [Serializable] public sealed class ClanRankingsRequest { public string kind; public int offset; }
    [Serializable] public sealed class BossFinishRequest { public string sessionId; public string outcome; public int bossHpPct; public int seconds; }
    [Serializable] public sealed class ArenaDefenseRequest { public string map; public List<ArenaTowerDto> towers = new List<ArenaTowerDto>(); }
    [Serializable] public sealed class ArenaStartRequest { public string token; public string friendId; }
    [Serializable] public sealed class ArenaFinishRequest { public string sessionId; public string outcome; public int waves; public int kills; public int seconds; public int baseHpPct; }
    [Serializable] public sealed class SeasonXpRequest { public string source; public string @ref; }
    [Serializable] public sealed class PassClaimRequest { public string seasonId; public int tier; public bool all; public string track; }
}
