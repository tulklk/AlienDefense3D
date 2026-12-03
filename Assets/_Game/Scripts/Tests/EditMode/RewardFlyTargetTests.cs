using AlienDefense.Progression;
using AlienDefense.UI.MainMenu;
using NUnit.Framework;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>After a level, coins / gems / XP fly up into the TopHUD and everything else (upgrade cards,
    /// blueprints, loot) flies down into the Inventory tab.</summary>
    public class RewardFlyTargetTests
    {
        [Test]
        public void Currencies_AndXp_StayInTheTopHud()
        {
            Assert.That(MainMenuResourcePresenter.IsInventoryReward(VictoryRewardType.Coins), Is.False);
            Assert.That(MainMenuResourcePresenter.IsInventoryReward(VictoryRewardType.Gems), Is.False);
            Assert.That(MainMenuResourcePresenter.IsInventoryReward(VictoryRewardType.Experience), Is.False);
        }

        [Test]
        public void Cards_Blueprints_AndLoot_GoToTheInventoryTab()
        {
            VictoryRewardType[] inventory =
            {
                VictoryRewardType.UfoBaseCard, VictoryRewardType.BlasterCard, VictoryRewardType.MortarCard,
                VictoryRewardType.FrostCard, VictoryRewardType.TeslaCard, VictoryRewardType.ReactorBlueprint,
                VictoryRewardType.AntiGravityBlueprint, VictoryRewardType.ZombieDna, VictoryRewardType.MutantDna,
                VictoryRewardType.BossCore, VictoryRewardType.BioSample, VictoryRewardType.AlienTech,
                VictoryRewardType.Scrap,
            };

            foreach (VictoryRewardType type in inventory)
            {
                Assert.That(MainMenuResourcePresenter.IsInventoryReward(type), Is.True, type.ToString());
            }
        }
    }
}
