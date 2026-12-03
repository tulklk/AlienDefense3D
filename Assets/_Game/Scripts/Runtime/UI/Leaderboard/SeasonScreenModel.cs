using System;
using System.Collections.Generic;
using AlienDefense.Leaderboards;

namespace AlienDefense.UI.Leaderboard
{
    /// <summary>What the SEASON tab shows, from real inputs only: does this build read a season board, is the player
    /// online, and the season answer of the SERVER (null when none / unreachable). Never a fake countdown.</summary>
    public enum SeasonScreenState
    {
        /// <summary>This build / UGS environment has no season board (seasons not released here).</summary>
        ComingSoon = 0,

        /// <summary>Seasons exist for this build but the server gave no season (no answer / no season defined).</summary>
        Unavailable = 1,
        Offline = 2,
        Upcoming = 3,
        Active = 4,
        Closing = 5,
        Finalizing = 6,
        Archived = 7
    }

    /// <summary>Season hero texts. <see cref="Live"/> = the season board can be shown (Active / Closing).</summary>
    public struct SeasonHeroModel
    {
        public SeasonScreenState State;
        public string Title;
        public string Status;
        public string Message;
        public bool Live;
        public bool Warning;
    }

    /// <summary>One card of the tier gallery (data only; the view picks the icon by <see cref="Tier"/>).</summary>
    public struct SeasonTierCardModel
    {
        public SeasonRankTier Tier;
        public string ShortName;
        public string FullName;
        public string Requirement;

        /// <summary>The player's standing reaches this tier (only with real season data).</summary>
        public bool Reached;

        /// <summary>The tier the player holds now (the gallery selects it first).</summary>
        public bool Current;
    }

    public static class SeasonScreenModel
    {
        private static readonly System.Globalization.CultureInfo Inv = System.Globalization.CultureInfo.InvariantCulture;

        public static SeasonScreenState StateOf(bool hasSeasonBoard, bool online, SeasonInfo? season, DateTime utcNow)
        {
            if (!hasSeasonBoard) return SeasonScreenState.ComingSoon;
            if (!season.HasValue || string.IsNullOrEmpty(season.Value.SeasonId)) return online ? SeasonScreenState.Unavailable : SeasonScreenState.Offline;
            switch (season.Value.PhaseAt(utcNow))
            {
                case SeasonPhase.Upcoming: return SeasonScreenState.Upcoming;
                case SeasonPhase.Active: return SeasonScreenState.Active;
                case SeasonPhase.Closing: return SeasonScreenState.Closing;
                case SeasonPhase.Finalizing: return SeasonScreenState.Finalizing;
                case SeasonPhase.Archived: return SeasonScreenState.Archived;
                default: return online ? SeasonScreenState.Unavailable : SeasonScreenState.Offline;
            }
        }

        /// <summary>Hero texts for a state. <paramref name="standing"/> only when the server gave the player's season score.</summary>
        public static SeasonHeroModel Hero(SeasonScreenState state, SeasonInfo? season, DateTime utcNow, SeasonStanding? standing)
        {
            var h = new SeasonHeroModel { State = state };
            SeasonInfo s = season ?? default;
            string name = SeasonName(s);
            switch (state)
            {
                case SeasonScreenState.ComingSoon:
                    h.Title = "GALACTIC SEASONS";
                    h.Status = "COMING SOON";
                    h.Message = "Seasons have not started yet. No points are counted and no countdown runs until a real season opens.";
                    break;
                case SeasonScreenState.Unavailable:
                    h.Title = "GALACTIC SEASONS";
                    h.Status = "SEASON DATA UNAVAILABLE";
                    h.Message = "Galactic Command did not report a season. Tap REFRESH to try again.";
                    h.Warning = true;
                    break;
                case SeasonScreenState.Offline:
                    h.Title = "GALACTIC SEASONS";
                    h.Status = "OFFLINE";
                    h.Message = "Connect to the Galactic network to see the current season.";
                    h.Warning = true;
                    break;
                case SeasonScreenState.Upcoming:
                    h.Title = "NEW GALACTIC SEASON";
                    h.Status = "STARTS " + s.StartUtc.ToUniversalTime().ToString("dd MMM yyyy  HH:mm", Inv) + " UTC";
                    h.Message = "Win campaign levels once it opens to earn season points.";
                    break;
                case SeasonScreenState.Active:
                case SeasonScreenState.Closing:
                    h.Title = name;
                    h.Status = (state == SeasonScreenState.Closing ? "CLOSING  -  ENDS IN " : "ACTIVE  -  ENDS IN ") + Remaining(s.EndUtc.ToUniversalTime() - utcNow);
                    h.Message = StandingLine(standing);
                    h.Live = true;
                    break;
                case SeasonScreenState.Finalizing:
                    h.Title = name;
                    h.Status = "FINALIZING RESULTS";
                    h.Message = "The season has ended. Late victories still count until " + s.GraceEndUtc.ToUniversalTime().ToString("dd MMM HH:mm", Inv) + " UTC.";
                    break;
                case SeasonScreenState.Archived:
                    h.Title = name;
                    h.Status = "SEASON ENDED";
                    h.Message = "Results are final. The next season has not started yet.";
                    break;
            }

            return h;
        }

        public static string SeasonName(SeasonInfo s)
        {
            if (s.SeasonNumber > 0) return "GALACTIC SEASON " + s.SeasonNumber;
            return string.IsNullOrEmpty(s.SeasonId) ? "GALACTIC SEASON" : "SEASON " + s.SeasonId.ToUpperInvariant();
        }

        /// <summary>"12d 4h" / "5h 12m" / "8m" (never negative).</summary>
        public static string Remaining(TimeSpan left)
        {
            if (left < TimeSpan.Zero) left = TimeSpan.Zero;
            if (left.TotalDays >= 1) return (int)left.TotalDays + "d " + left.Hours + "h";
            if (left.TotalHours >= 1) return left.Hours + "h " + left.Minutes + "m";
            return Math.Max(0, left.Minutes) + "m";
        }

        public static string StandingLine(SeasonStanding? standing)
        {
            if (!standing.HasValue || standing.Value.Score <= 0) return "No season points yet - win a level this season.";
            SeasonStanding st = standing.Value;
            string tier = st.Display == SeasonRankTier.Unranked ? "Unranked" : SeasonRules.DisplayName(st.Display);
            return "Your tier: " + tier + "  -  " + st.Score.ToString("N0", Inv) + " pts" + (st.Rank > 0 ? "  -  #" + st.Rank.ToString("N0", Inv) : string.Empty);
        }

        public static string ShortName(SeasonRankTier tier)
        {
            switch (tier)
            {
                case SeasonRankTier.Bronze: return "BRONZE";
                case SeasonRankTier.Silver: return "SILVER";
                case SeasonRankTier.Gold: return "GOLD";
                case SeasonRankTier.Platinum: return "PLATINUM";
                case SeasonRankTier.Diamond: return "DIAMOND";
                case SeasonRankTier.GalacticElite: return "ELITE";
                case SeasonRankTier.CosmicLegend: return "LEGEND";
                default: return "UNRANKED";
            }
        }

        /// <summary>The seven tiers, lowest first, with their real requirement (thresholds / position rules from
        /// LeaderboardConfig - nothing invented). Reached / Current only from a real standing.</summary>
        public static SeasonTierCardModel[] Tiers(IReadOnlyList<int> thresholds, int eliteMinScore, int legendMinScore, SeasonStanding? standing)
        {
            var cards = new SeasonTierCardModel[7];
            for (int i = 0; i < cards.Length; i++)
            {
                var tier = (SeasonRankTier)(i + 1);
                string requirement;
                if (tier <= SeasonRankTier.Diamond)
                {
                    requirement = thresholds != null && i < thresholds.Count && thresholds[i] > 0
                        ? "Reach " + thresholds[i].ToString("N0", Inv) + " season points"
                        : "Season points tier";
                }
                else if (tier == SeasonRankTier.GalacticElite)
                {
                    requirement = "Top 100 on the season board" + MinScore(eliteMinScore);
                }
                else
                {
                    requirement = "Top 10 on the season board" + MinScore(legendMinScore);
                }

                bool reached = false, current = false;
                if (standing.HasValue && standing.Value.Score > 0)
                {
                    SeasonStanding st = standing.Value;
                    reached = tier <= SeasonRankTier.Diamond ? st.PointTier >= tier : st.Title >= tier;
                    current = st.Display == tier;
                }

                cards[i] = new SeasonTierCardModel
                {
                    Tier = tier, ShortName = ShortName(tier), FullName = SeasonRules.DisplayName(tier).ToUpperInvariant(),
                    Requirement = requirement, Reached = reached, Current = current,
                };
            }

            return cards;
        }

        /// <summary>Index the gallery selects first: the player's tier, else Bronze (the first goal).</summary>
        public static int InitialSelection(SeasonTierCardModel[] cards)
        {
            if (cards == null) return 0;
            for (int i = 0; i < cards.Length; i++)
            {
                if (cards[i].Current) return i;
            }

            return 0;
        }

        private static string MinScore(int min) => min > 0 && min < int.MaxValue ? "  -  " + min.ToString("N0", Inv) + "+ pts" : string.Empty;
    }
}
