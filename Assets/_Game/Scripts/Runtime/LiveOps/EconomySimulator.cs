using System;
using System.Collections.Generic;
using System.Text;

namespace AlienDefense.LiveOps
{
    /// <summary>Inputs of the economy model, read from the REAL configuration by the Editor tool (PlayerProfileDefaults, the
    /// campaign LevelDefinitions, MissionCatalog, DefenseMetaConfig, DailyRewardCalculator, galactic_events DEFAULTS). All
    /// integers; nothing here is a balance decision.</summary>
    public sealed class EconomyModel
    {
        public int EnergyMax = 60;
        public int CampaignEnergyCost = 5;
        public float EnergyRegenMinutes = 8f;
        public int GiftEnergyPerDayMax = 20;

        /// <summary>Per campaign level (catalog order): coins / xp per win, first-clear extras.</summary>
        public readonly List<int[]> Levels = new List<int[]>(); // {coins, xp, firstCoins, firstXp, gems, firstGems}

        public int[] DailyLoginCoins = { 20, 30, 40, 60, 80, 100, 150 };
        public int DailyLoginDay7Gems = 10;
        public int DailyMissionCoins, DailyMissionGems, WeeklyMissionCoins, WeeklyMissionGems;

        /// <summary>Per event mode: {energyCost, attemptsPerDay, avgCoinsPerBattle, avgGemsPerBattle, avgXpPerBattle}.</summary>
        public readonly Dictionary<string, int[]> EventModes = new Dictionary<string, int[]>();

        /// <summary>Coin cost of tower level 2, 3, ... (DefenseMetaConfig) - the main coin sink modelled.</summary>
        public readonly List<int> TowerUpgradeCoinCosts = new List<int>();
        public int TowersOwned = 3;
    }

    /// <summary>A player pattern for the simulation.</summary>
    public sealed class EconomyArchetype
    {
        public string Name;
        public int SessionsPerDay;
        public int MaxBattlesPerSession;
        public float WinRate;
        public int GiftsClaimedPerDay;
        public int EventBattlesPerDay;
        public float DailyMissionCompletion;
        public float WeeklyMissionCompletion;
        public int StartLevelIndex;
    }

    public struct EconomyDay
    {
        public int Day;
        public long Coins, Gems, Xp, EnergySpent, EnergyFromGifts, CampaignBattles, EventBattles, CoinsSpent, TowerLevelsBought;
    }

    /// <summary>Deterministic day-by-day model of sources (campaign wins, first clears, daily login, missions, event battles,
    /// friend gifts) and sinks (battle energy, tower upgrades with coins). Integer-safe (long accumulators, clamped inputs).
    /// Reproducible: same model + archetype = same numbers. Used for the baseline report; empirical balancing is final QA.</summary>
    public static class EconomySimulator
    {
        public static List<EconomyDay> Run(EconomyModel m, EconomyArchetype a, int days)
        {
            var result = new List<EconomyDay>(days);
            days = Math.Max(1, Math.Min(days, 365));
            int energy = m.EnergyMax;
            int regenPerDay = (int)Math.Floor(1440.0 / Math.Max(0.1, m.EnergyRegenMinutes));
            int level = Math.Max(0, Math.Min(a.StartLevelIndex, Math.Max(0, m.Levels.Count - 1)));
            var cleared = new HashSet<int>();
            for (int i = 0; i < level; i++) cleared.Add(i);
            long coins = 0, coinsSpent = 0;
            int towerLevelsBought = 0;
            for (int d = 1; d <= days; d++)
            {
                var day = new EconomyDay { Day = d };
                int gifts = Math.Min(m.GiftEnergyPerDayMax, Math.Max(0, a.GiftsClaimedPerDay) * 2);
                day.EnergyFromGifts = gifts;
                int budget = energy + regenPerDay + gifts; // regen while away; the bar caps between sessions (approximation)
                budget = Math.Min(budget, m.EnergyMax * Math.Max(1, a.SessionsPerDay) + gifts);
                int maxBattles = Math.Max(0, a.SessionsPerDay * a.MaxBattlesPerSession);
                int battles = 0;

                // event battles first (they have daily attempts), then campaign with what is left
                foreach (KeyValuePair<string, int[]> ev in m.EventModes)
                {
                    int want = Math.Min(a.EventBattlesPerDay - (int)day.EventBattles, ev.Value[1]);
                    for (int i = 0; i < want && battles < maxBattles && budget >= ev.Value[0]; i++)
                    {
                        budget -= ev.Value[0];
                        day.EnergySpent += ev.Value[0];
                        day.Coins += ev.Value[2];
                        day.Gems += ev.Value[3];
                        day.Xp += ev.Value[4];
                        day.EventBattles++;
                        battles++;
                    }
                }

                float winCarry = 0f;
                while (battles < maxBattles && budget >= m.CampaignEnergyCost && m.Levels.Count > 0)
                {
                    budget -= m.CampaignEnergyCost;
                    day.EnergySpent += m.CampaignEnergyCost;
                    day.CampaignBattles++;
                    battles++;
                    winCarry += a.WinRate;
                    if (winCarry < 1f) continue;
                    winCarry -= 1f;
                    int[] l = m.Levels[level];
                    day.Coins += l[0];
                    day.Xp += l[1];
                    day.Gems += l[4];
                    if (cleared.Add(level))
                    {
                        day.Coins += l[2];
                        day.Xp += l[3];
                        day.Gems += l[5];
                        if (level < m.Levels.Count - 1) level++;
                    }
                }

                energy = Math.Max(0, Math.Min(m.EnergyMax, budget));
                day.Coins += m.DailyLoginCoins.Length > 0 ? m.DailyLoginCoins[(d - 1) % m.DailyLoginCoins.Length] : 0;
                if (d % 7 == 0) day.Gems += m.DailyLoginDay7Gems;
                day.Coins += (long)Math.Round(m.DailyMissionCoins * Clamp01(a.DailyMissionCompletion));
                day.Gems += (long)Math.Round(m.DailyMissionGems * Clamp01(a.DailyMissionCompletion));
                if (d % 7 == 0)
                {
                    day.Coins += (long)Math.Round(m.WeeklyMissionCoins * Clamp01(a.WeeklyMissionCompletion));
                    day.Gems += (long)Math.Round(m.WeeklyMissionGems * Clamp01(a.WeeklyMissionCompletion));
                }

                coins += day.Coins;
                // sink: buy tower levels in order while affordable (all owned towers share the cost ladder)
                while (m.TowerUpgradeCoinCosts.Count > 0)
                {
                    int ladder = towerLevelsBought / Math.Max(1, m.TowersOwned);
                    if (ladder >= m.TowerUpgradeCoinCosts.Count) break;
                    int cost = m.TowerUpgradeCoinCosts[ladder];
                    if (cost <= 0 || coins < cost) break;
                    coins -= cost;
                    coinsSpent += cost;
                    day.CoinsSpent += cost;
                    towerLevelsBought++;
                    day.TowerLevelsBought++;
                }

                result.Add(day);
            }

            return result;
        }

        private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;

        public static List<EconomyArchetype> DefaultArchetypes() => new List<EconomyArchetype>
        {
            new EconomyArchetype { Name = "New / casual", SessionsPerDay = 2, MaxBattlesPerSession = 3, WinRate = 0.7f, GiftsClaimedPerDay = 0, EventBattlesPerDay = 0, DailyMissionCompletion = 0.3f, WeeklyMissionCompletion = 0.1f, StartLevelIndex = 0 },
            new EconomyArchetype { Name = "Progressing / casual", SessionsPerDay = 2, MaxBattlesPerSession = 4, WinRate = 0.75f, GiftsClaimedPerDay = 3, EventBattlesPerDay = 2, DailyMissionCompletion = 0.5f, WeeklyMissionCompletion = 0.4f, StartLevelIndex = 2 },
            new EconomyArchetype { Name = "Progressing / active", SessionsPerDay = 5, MaxBattlesPerSession = 4, WinRate = 0.8f, GiftsClaimedPerDay = 8, EventBattlesPerDay = 6, DailyMissionCompletion = 0.9f, WeeklyMissionCompletion = 0.8f, StartLevelIndex = 2 },
            new EconomyArchetype { Name = "Advanced / active", SessionsPerDay = 6, MaxBattlesPerSession = 5, WinRate = 0.85f, GiftsClaimedPerDay = 10, EventBattlesPerDay = 10, DailyMissionCompletion = 1f, WeeklyMissionCompletion = 1f, StartLevelIndex = 4 },
        };

        /// <summary>Markdown summary at day 1 / 7 / 30 per archetype.</summary>
        public static string Report(EconomyModel m, IEnumerable<EconomyArchetype> archetypes)
        {
            var sb = new StringBuilder(4096);
            sb.Append("| Archetype | Day | Coins earned | Coins spent | Gems | XP | Campaign battles | Event battles | Energy spent | Gift energy |\n");
            sb.Append("|---|---|---|---|---|---|---|---|---|---|\n");
            foreach (EconomyArchetype a in archetypes)
            {
                List<EconomyDay> days = Run(m, a, 30);
                foreach (int checkpoint in new[] { 1, 7, 30 })
                {
                    long c = 0, s = 0, g = 0, x = 0, cb = 0, eb = 0, e = 0, ge = 0;
                    for (int i = 0; i < checkpoint && i < days.Count; i++)
                    {
                        c += days[i].Coins; s += days[i].CoinsSpent; g += days[i].Gems; x += days[i].Xp;
                        cb += days[i].CampaignBattles; eb += days[i].EventBattles; e += days[i].EnergySpent; ge += days[i].EnergyFromGifts;
                    }

                    sb.Append("| ").Append(a.Name).Append(" | ").Append(checkpoint).Append(" | ").Append(c).Append(" | ").Append(s).Append(" | ").Append(g).Append(" | ")
                        .Append(x).Append(" | ").Append(cb).Append(" | ").Append(eb).Append(" | ").Append(e).Append(" | ").Append(ge).Append(" |\n");
                }
            }

            return sb.ToString();
        }
    }
}
