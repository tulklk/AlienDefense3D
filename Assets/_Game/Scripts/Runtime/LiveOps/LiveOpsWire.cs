using System;
using System.Collections.Generic;

namespace AlienDefense.LiveOps
{
    // Wire classes of Cloud Code galactic_events (Assets/_Game/UGS/CloudCode/galactic_events.js). JsonUtility: every field the
    // script returns exists here (Backend/UGS/CloudCode/tests/galactic_events.test.js pins the field lists on both sides).
    // Request payloads are JsonUtility-serialized too, so every field of a request class is always sent.

    [Serializable]
    public sealed class LiveOpsFlagsDto
    {
        public bool events;
        public bool survival;
        public bool zombieInvasion;
        public bool bossHunt;
        public bool dailyChallenge;
        public bool goldRush;
        public bool towerChallenge;
        public bool cosmicTreasure;
        public bool weekend;
        public bool eventMissions;
        public bool onboarding;
        public bool analytics;
        public bool rankRewards;
    }

    [Serializable]
    public sealed class AnnouncementDto
    {
        public string id;
        public string title;
        public string body;
        public long startsAt;
        public long endsAt;
        public int priority;
    }

    [Serializable]
    public sealed class MaintenanceDto
    {
        public bool active;
        public string title;
        public string body;
        public long endsAt;
    }

    [Serializable]
    public sealed class FeatureUnlocksDto
    {
        /// <summary>Campaign levels completed before the Events entry appears.</summary>
        public int events;
        public int friends;
        public int missions;
        public int bossHunt;
    }

    [Serializable]
    public sealed class LiveOpsConfigDto
    {
        public int schema;
        public int version;
        public long serverNow;
        public string minAppVersion;
        public LiveOpsFlagsDto flags = new LiveOpsFlagsDto();
        public List<AnnouncementDto> announcements = new List<AnnouncementDto>();
        public MaintenanceDto maintenance = new MaintenanceDto();
        public FeatureUnlocksDto unlocks = new FeatureUnlocksDto();
    }

    [Serializable]
    public sealed class ModifierDto
    {
        public string id;
        public int value;
    }

    [Serializable]
    public sealed class RewardDto
    {
        public int coins;
        public int gems;
        public int xp;

        public bool IsEmpty => coins <= 0 && gems <= 0 && xp <= 0;
    }

    [Serializable]
    public sealed class MilestoneDto
    {
        public string id;
        public int score;
        public int coins;
        public int gems;
        public int xp;
        public bool reached;
        public bool claimed;
    }

    [Serializable]
    public sealed class EventDto
    {
        public string instanceId;
        public string eventId;
        public int eventVersion;
        public string modeId;
        public int kind;
        /// <summary>daily | weekly | weekend | special</summary>
        public string category;
        public string title;
        public long startsAt;
        public long endsAt;
        public long entryDeadline;
        public long claimDeadline;
        /// <summary>upcoming | active | completed | claimable | expired | disabled</summary>
        public string state;
        public int priority;
        public bool featured;
        public int minLevel;
        public int requiredLevels;
        public bool locked;
        public string lockReason;
        public int energyCost;
        public int attemptsPerDay;
        public int attemptsUsed;
        public int attemptsLeft;
        public List<string> difficulties = new List<string>();
        public List<ModifierDto> modifiers = new List<ModifierDto>();
        public List<MilestoneDto> milestones = new List<MilestoneDto>();
        public RewardDto firstClear = new RewardDto();
        public bool firstClearDone;
        public RewardDto completion = new RewardDto();
        public int best;
        public int bestWave;
        public int clears;
        public string leaderboardId;
        public int configVersion;
    }

    [Serializable]
    public sealed class GrantDto
    {
        public string tx;
        public int coins;
        public int gems;
        public int xp;
        public string source;
        public long at;
        /// <summary>Server wallet (migrated accounts): Gems of this grant the server already paid into wallet_v1. Absent / 0 =
        /// none (JsonUtility then leaves an empty instance).</summary>
        public GrantWalletDto wallet;
    }

    [Serializable]
    public sealed class GrantWalletDto
    {
        public int gems;
        public int after;
        public int rev;
    }

    [Serializable]
    public sealed class TicketDto
    {
        public string sessionId;
        public string instanceId;
        public string eventId;
        public int eventVersion;
        public string modeId;
        public int kind;
        public int configVersion;
        public string difficulty;
        public int seed;
        public List<ModifierDto> modifiers = new List<ModifierDto>();
        public int timeLimitSec;
        public int targetWaves;
        public int energyCost;
        public long startedAt;
        public long expiresAt;
    }

    [Serializable]
    public sealed class EventsStateDto
    {
        public long serverNow;
        public string dayKey;
        public string weekKey;
        public List<EventDto> events = new List<EventDto>();
        public List<GrantDto> pending = new List<GrantDto>();
        public TicketDto active;
        public bool hasActive;
    }

    [Serializable]
    public sealed class BattleResultDto
    {
        public string sessionId;
        public string outcome;
        public int score;
        public int best;
        public bool newBest;
        public bool firstClear;
        public List<string> milestonesReached = new List<string>();
        public GrantDto grant;
        public bool hasGrant;
        public int attemptsLeft;
    }

    [Serializable]
    public sealed class StartDataDto
    {
        public TicketDto ticket;
        public long serverNow;
    }

    [Serializable]
    public sealed class FinishDataDto
    {
        public BattleResultDto result;
        public List<GrantDto> pending = new List<GrantDto>();
        public long serverNow;
    }

    [Serializable]
    public sealed class ClaimDataDto
    {
        public GrantDto grant;
        public bool hasGrant;
        public List<GrantDto> pending = new List<GrantDto>();
        public long serverNow;
    }

    [Serializable]
    public sealed class AckDataDto
    {
        public int acknowledged;
    }

    // ---- requests

    [Serializable] public sealed class EmptyRequest { public int v = 1; }

    [Serializable]
    public sealed class StartRequest
    {
        public string instanceId;
        public string difficulty;
        public string appVersion;
        public int playerLevel;
        public int levelsCompleted;
    }

    [Serializable]
    public sealed class FinishRequest
    {
        public string sessionId;
        /// <summary>victory | defeat | timeout</summary>
        public string outcome;
        public int waves;
        public int kills;
        public int bosses;
        public int bossHpPct;
        public int seconds;
        public int baseHpPct;
        public int towersBuilt;
        public int upgrades;
        public List<string> objectives = new List<string>();
    }

    [Serializable] public sealed class SessionRequest { public string sessionId; }
    [Serializable] public sealed class ClaimRequest { public string instanceId; }
    [Serializable] public sealed class AckRequest { public List<string> txIds = new List<string>(); }
}
