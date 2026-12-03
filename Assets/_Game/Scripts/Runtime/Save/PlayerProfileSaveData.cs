using System;
using System.Collections.Generic;

namespace AlienDefense.Save
{
    /// <summary>Root save document. Plain data only (no ScriptableObject/GameObject/MonoBehaviour references) so it
    /// can round-trip through JsonUtility and survive across app versions via SaveMigrationPipeline.</summary>
    [Serializable]
    public sealed class PlayerProfileSaveData
    {
        public int SaveVersion;
        public string ProfileId;
        public long CreatedUtcTicks;
        public long LastUpdatedUtcTicks;
        public string HighestUnlockedLevelId;
        public List<LevelProgressSaveData> LevelProgress = new List<LevelProgressSaveData>();
        public List<string> UnlockedTowerIds = new List<string>();
        public List<PermanentTowerUpgradeSaveData> TowerUpgrades = new List<PermanentTowerUpgradeSaveData>();

        /// <summary>Permanent UFO Base level index (0 = level 1). Absent in older saves, which read back as 0.</summary>
        public int BaseDefenseLevel;
        public List<MetaItemStackSaveData> Inventory = new List<MetaItemStackSaveData>();

        /// <summary>Equipment pieces the player owns, at most one entry per piece. Added in save version 5.</summary>
        public List<EquipmentSaveData> Equipment = new List<EquipmentSaveData>();

        /// <summary>Artifact stacks, keyed by (item, rarity). Added in save version 5.</summary>
        public List<ArtifactSaveData> Artifacts = new List<ArtifactSaveData>();

        /// <summary>Base buildings the player has started or finished. Added in save version 6.</summary>
        public List<BaseBuildingSaveData> BaseBuildings = new List<BaseBuildingSaveData>();

        public int MetaCurrency;
        public int Gems;

        /// <summary>Lifetime player XP earned from level rewards.</summary>
        public int PlayerExperience;

        /// <summary>Lobby energy spent to start a level, as of <see cref="PlayEnergyUpdatedUtcTicks"/>. Regeneration since
        /// then is computed from the clock (PlayEnergyService), never ticked into the save.</summary>
        public int PlayEnergy;

        /// <summary>0 = never initialised (an older save or a new profile): the player starts with a full bar.</summary>
        public long PlayEnergyUpdatedUtcTicks;

        /// <summary>Energy refills bought with Gems on the local day <see cref="GemEnergyRefillDay"/> (yyyyMMdd), for
        /// the daily limit (ResourceRefillConfig). Additive fields: older saves read 0 = none used. Added 2026-11-29.</summary>
        public int GemEnergyRefillDay;
        public int GemEnergyRefillCount;

        /// <summary>Most recent victory reward transactions (level id + run id). A run whose id is already here
        /// has been paid, so a repeated victory callback can never pay it twice. Capped, oldest dropped.</summary>
        public List<string> RewardTransactions = new List<string>();
        public int VipTier;
        public string DisplayName;
        public int AvatarId;

        /// <summary>Frame cosmetic id chosen while the online cosmetics service is off (local starter frames only); empty = default.</summary>
        public string FrameId;

        /// <summary>Collection cosmetics bought with the device wallet (coins / diamonds). Free ones are implicit. Never shrinks.</summary>
        public List<string> OwnedCosmetics = new List<string>();
        public PlayerStatisticsSaveData Statistics = new PlayerStatisticsSaveData();
        public DailyRewardSaveData DailyReward = new DailyRewardSaveData();
        public DailyQuestSaveData DailyQuest = new DailyQuestSaveData();
        public SettingsSaveData Settings = new SettingsSaveData();
        public TutorialProgressSaveData Tutorial = new TutorialProgressSaveData();

        /// <summary>Shop purchases, VIP / privilege expiry, extra construction queues. Absent in older saves, which
        /// SaveValidator repairs to an empty record (nothing bought).</summary>
        public ShopSaveData Shop = new ShopSaveData();

        /// <summary>Inventory entries the player has not looked at yet ("eq:id", "art:id:rarity", "item:id") - the
        /// red "!" badges. Absent in older saves (nothing is new).</summary>
        public List<string> InventoryNew = new List<string>();

        /// <summary>Research Center levels. Added in save version 7 (older saves: nothing researched).</summary>
        public ResearchSaveData Research = new ResearchSaveData();

        /// <summary>UFO evolution path. Added in save version 8 (older saves: the starting UFO).</summary>
        public UfoEvolutionSaveData UfoEvolution = new UfoEvolutionSaveData();

        /// <summary>Towers unlocked but not opened yet on the Defense tab (the NEW badge). Added in save version 9
        /// (older saves: nothing new).</summary>
        public List<string> NewTowerIds = new List<string>();

        /// <summary>Galactic Missions (daily / weekly / campaign / achievements). Added in save version 10 (older
        /// saves: nothing tracked yet; lifetime counters are back-filled from Statistics once).</summary>
        public MissionsSaveData Missions = new MissionsSaveData();

        /// <summary>Personal leaderboard records of this device. Added in save version 10.</summary>
        public LeaderboardSaveData Leaderboard = new LeaderboardSaveData();

        /// <summary>v12: owner (Unity Player ID + UGS environment) and commander-name sources. See AccountSaveData.</summary>
        public AccountSaveData Account = new AccountSaveData();

        /// <summary>Galactic Saucer Collection (2026-11-28). Absent in older saves = only the default saucer, equipped.</summary>
        public SaucerSaveData Saucers = new SaucerSaveData();

        /// <summary>Galactic Mail Center per-account mail state (2026-11-30). Absent in older saves = no mail state yet.</summary>
        public MailSaveData Mail = new MailSaveData();
    }
}
