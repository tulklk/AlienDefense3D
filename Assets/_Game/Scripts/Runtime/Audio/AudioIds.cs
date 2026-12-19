namespace AlienDefense.Audio
{
    /// <summary>Sound event ids used by code. The catalog maps each to clips; a missing id is simply silent.</summary>
    public static class AudioIds
    {
        // UI
        public const string UiClick = "ui.click";
        public const string UiTab = "ui.tab";
        public const string UiOpen = "ui.popup.open";
        public const string UiClose = "ui.popup.close";
        public const string UiConfirm = "ui.confirm";
        public const string UiCancel = "ui.cancel";
        public const string UiError = "ui.error";
        public const string UiNotification = "ui.notification";

        // rewards
        public const string RewardCoin = "reward.coin";
        public const string RewardCommon = "reward.common";
        public const string RewardRare = "reward.rare";
        public const string RewardLevelUp = "reward.levelup";
        public const string RewardQuest = "reward.quest";
        public const string RewardChest = "reward.chest";

        // UFO
        public const string UfoHover = "ufo.hover.loop";
        public const string UfoPowerOn = "ufo.power.on";
        public const string UfoBeamStart = "ufo.beam.start";
        public const string UfoBeamLoop = "ufo.beam.loop";
        public const string UfoBeamStop = "ufo.beam.stop";
        public const string UfoAbsorb = "ufo.absorb";
        public const string UfoAbsorbProp = "ufo.absorb.prop";
        public const string UfoEnergy = "ufo.energy";
        public const string UfoMissile = "ufo.missile";
        public const string UfoCargoFull = "ufo.cargo.full";

        // combat flow
        public const string Build = "combat.build";
        public const string Upgrade = "combat.upgrade";
        public const string Sell = "combat.sell";
        public const string Countdown = "combat.countdown";
        public const string WaveStart = "combat.wave.start";
        public const string WaveComplete = "combat.wave.complete";
        public const string FinalWave = "combat.wave.final";
        public const string BossWarning = "combat.boss.warning";
        public const string BaseHit = "combat.base.hit";
        public const string BaseCritical = "combat.base.critical";
        public const string Victory = "combat.victory";
        public const string Defeat = "combat.defeat";

        // enemies
        public const string ZombieGroan = "enemy.zombie.groan";
        public const string ZombieDeath = "enemy.zombie.death";
        public const string BossRoar = "enemy.boss.roar";
        public const string BossDeath = "enemy.boss.death";
    }
}
