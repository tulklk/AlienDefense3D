using System;
using AlienDefense.Leaderboards;
using AlienDefense.UI.Leaderboard;
using NUnit.Framework;

namespace AlienDefense.Tests.EditMode
{
    /// <summary>GALACTIC UI 8.0 Season tab: states come only from real inputs (season board in this build, online,
    /// the server's season answer), no countdown outside a live season, tier cards from LeaderboardConfig rules.</summary>
    public sealed class SeasonScreenModelTests
    {
        private static readonly DateTime Now = new DateTime(2026, 11, 24, 12, 0, 0, DateTimeKind.Utc);
        private static readonly int[] Thresholds = { 1000, 2500, 4500, 7000, 9500 };

        private static SeasonInfo Season(DateTime start, DateTime end, int number = 3) =>
            new SeasonInfo("s003", start, end, 1, 0, null, 0, false, number, end.AddHours(6));

        [Test]
        public void NoSeasonBoardInThisBuild_IsComingSoon_NeverACountdown()
        {
            Assert.AreEqual(SeasonScreenState.ComingSoon, SeasonScreenModel.StateOf(false, true, null, Now));
            SeasonHeroModel h = SeasonScreenModel.Hero(SeasonScreenState.ComingSoon, null, Now, null);
            Assert.AreEqual("COMING SOON", h.Status);
            Assert.IsFalse(h.Live);
            StringAssert.DoesNotContain("ENDS IN", h.Status + h.Message);
        }

        [Test]
        public void BoardButNoAnswer_IsOfflineOrUnavailable()
        {
            Assert.AreEqual(SeasonScreenState.Offline, SeasonScreenModel.StateOf(true, false, null, Now));
            Assert.AreEqual(SeasonScreenState.Unavailable, SeasonScreenModel.StateOf(true, true, null, Now));
            Assert.IsTrue(SeasonScreenModel.Hero(SeasonScreenState.Offline, null, Now, null).Warning);
        }

        [Test]
        public void Upcoming_ShowsTheExactStart_NoCountdown()
        {
            SeasonInfo s = Season(new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc), new DateTime(2026, 12, 29, 0, 0, 0, DateTimeKind.Utc));
            Assert.AreEqual(SeasonScreenState.Upcoming, SeasonScreenModel.StateOf(true, true, s, Now));
            SeasonHeroModel h = SeasonScreenModel.Hero(SeasonScreenState.Upcoming, s, Now, null);
            Assert.AreEqual("NEW GALACTIC SEASON", h.Title);
            Assert.AreEqual("STARTS 01 Dec 2026  00:00 UTC", h.Status);
            StringAssert.DoesNotContain("ENDS IN", h.Status);
        }

        [Test]
        public void Active_And_Closing_CountDownToTheServerEnd()
        {
            SeasonInfo s = Season(Now.AddDays(-10), Now.AddDays(12).AddHours(4));
            Assert.AreEqual(SeasonScreenState.Active, SeasonScreenModel.StateOf(true, true, s, Now));
            SeasonHeroModel h = SeasonScreenModel.Hero(SeasonScreenState.Active, s, Now, null);
            Assert.IsTrue(h.Live);
            Assert.AreEqual("ACTIVE  -  ENDS IN 12d 4h", h.Status);
            Assert.AreEqual("GALACTIC SEASON 3", h.Title);

            SeasonInfo closing = Season(Now.AddDays(-27), Now.AddHours(5).AddMinutes(12));
            Assert.AreEqual(SeasonScreenState.Closing, SeasonScreenModel.StateOf(true, true, closing, Now));
            Assert.AreEqual("CLOSING  -  ENDS IN 5h 12m", SeasonScreenModel.Hero(SeasonScreenState.Closing, closing, Now, null).Status);
        }

        [Test]
        public void Finalizing_And_Archived_AreNotLive()
        {
            SeasonInfo finalizing = Season(Now.AddDays(-28), Now.AddHours(-2));
            Assert.AreEqual(SeasonScreenState.Finalizing, SeasonScreenModel.StateOf(true, true, finalizing, Now));
            Assert.IsFalse(SeasonScreenModel.Hero(SeasonScreenState.Finalizing, finalizing, Now, null).Live);
            SeasonInfo archived = Season(Now.AddDays(-40), Now.AddDays(-12));
            Assert.AreEqual(SeasonScreenState.Archived, SeasonScreenModel.StateOf(true, true, archived, Now));
            Assert.AreEqual("SEASON ENDED", SeasonScreenModel.Hero(SeasonScreenState.Archived, archived, Now, null).Status);
        }

        [Test]
        public void ActiveStandingLine_UsesTheRealScore_OrSaysThereIsNone()
        {
            SeasonInfo s = Season(Now.AddDays(-1), Now.AddDays(5));
            StringAssert.Contains("No season points yet", SeasonScreenModel.Hero(SeasonScreenState.Active, s, Now, null).Message);
            SeasonStanding st = SeasonRules.Resolve(4800, 37, Thresholds, 6000, 9500, false);
            Assert.AreEqual("Your tier: Gold Commander  -  4,800 pts  -  #37", SeasonScreenModel.Hero(SeasonScreenState.Active, s, Now, st).Message);
        }

        [Test]
        public void Tiers_AreTheSevenRealTiers_WithRequirementsFromConfig()
        {
            SeasonTierCardModel[] cards = SeasonScreenModel.Tiers(Thresholds, 6000, 9500, null);
            Assert.AreEqual(7, cards.Length);
            Assert.AreEqual(SeasonRankTier.Bronze, cards[0].Tier);
            Assert.AreEqual(SeasonRankTier.CosmicLegend, cards[6].Tier);
            Assert.AreEqual("Reach 1,000 season points", cards[0].Requirement);
            Assert.AreEqual("Reach 9,500 season points", cards[4].Requirement);
            Assert.AreEqual("Top 100 on the season board  -  6,000+ pts", cards[5].Requirement);
            Assert.AreEqual("Top 10 on the season board  -  9,500+ pts", cards[6].Requirement);
            Assert.AreEqual("GALACTIC ELITE", cards[5].FullName);
            for (int i = 0; i < cards.Length; i++) Assert.IsFalse(cards[i].Reached || cards[i].Current, "nothing reached without a real standing");
            Assert.AreEqual(0, SeasonScreenModel.InitialSelection(cards), "no standing: the first goal (Bronze) is selected");
        }

        [Test]
        public void Tiers_MarkReachedAndCurrent_FromTheStandingOnly()
        {
            SeasonStanding st = SeasonRules.Resolve(4800, 37, Thresholds, 6000, 9500, false);
            SeasonTierCardModel[] cards = SeasonScreenModel.Tiers(Thresholds, 6000, 9500, st);
            Assert.IsTrue(cards[0].Reached && cards[1].Reached && cards[2].Reached);
            Assert.IsFalse(cards[3].Reached, "platinum not reached at 4,800");
            Assert.IsFalse(cards[5].Reached, "rank 37 with 4,800 pts is not Elite (min score 6,000)");
            Assert.IsTrue(cards[2].Current);
            Assert.AreEqual(2, SeasonScreenModel.InitialSelection(cards));
        }

        [Test]
        public void Remaining_NeverNegative()
        {
            Assert.AreEqual("0m", SeasonScreenModel.Remaining(TimeSpan.FromMinutes(-5)));
            Assert.AreEqual("8m", SeasonScreenModel.Remaining(TimeSpan.FromMinutes(8.5)));
        }
    }
}
