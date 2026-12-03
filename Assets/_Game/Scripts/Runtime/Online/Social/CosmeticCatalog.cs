using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace AlienDefense.Online.Social
{
    public enum CosmeticKind
    {
        Title,
        Frame,
        Avatar
    }

    /// <summary>How a collection cosmetic is acquired: free (owned by everyone) or bought with coins / diamonds.</summary>
    public enum CosmeticCurrency
    {
        Free,
        Coin,
        Diamond
    }

    public enum CosmeticRarity
    {
        Common,
        Rare,
        Epic,
        Legendary,
        Mythic
    }

    /// <summary>A title, an avatar frame or an avatar portrait. Requirements use the server's wording: "stat>=value" joined by "&amp;";
    /// "rank>=N" means a verified campaign rank between 1 and N.</summary>
    public sealed class CosmeticDefinition
    {
        public string Id;
        public CosmeticKind Kind;
        public CosmeticRarity Rarity;
        public string Name;
        public string Description;
        public string Requirements;
        public bool IsDefault => string.IsNullOrEmpty(Requirements);

        /// <summary>Collection order 1..20 (the supplied art file number); 0 for titles.</summary>
        public int Slot;
        public CosmeticCurrency Currency;
        public int Price;
        public bool IsPurchasable => Currency != CosmeticCurrency.Free && Price > 0;

        /// <summary>Slots 11-20 carry a unique animation profile (see CosmeticFxLibrary).</summary>
        public bool IsAnimated => Slot >= 11;

        /// <summary>Short flavour line (avatars / frames of the Galactic Commanders Collection); empty when none.</summary>
        public string Lore => CosmeticCatalog.LoreOf(Id);
    }

    /// <summary>An achievement group the server can check itself (only these can be pinned to the public showcase).</summary>
    public sealed class BadgeRule
    {
        public string Group;
        public string Stat;
        public long[] Tiers;
    }

    /// <summary>Server-checked numbers behind the unlocks (from the "cosmetics" answer). -1 = unknown.</summary>
    public sealed class CosmeticStats
    {
        public long Zombies = -1;
        public long LevelsCompleted = -1;
        public long Level = -1;
        public long Power = -1;
        public long Victories = -1;
        public long Friends = -1;
        public long GiftsSent = -1;

        /// <summary>Verified campaign rank (1-based); -1 = unranked.</summary>
        public long Rank = -1;

        public long Get(string stat)
        {
            switch (stat)
            {
                case "zombies": return Zombies;
                case "levelsCompleted": return LevelsCompleted;
                case "level": return Level;
                case "power": return Power;
                case "victories": return Victories;
                case "friends": return Friends;
                case "giftsSent": return GiftsSent;
                case "rank": return Rank;
                default: return -1;
            }
        }
    }

    /// <summary>The titles / avatar frames catalog. MIRROR of COSMETICS + BADGES in galactic_social.js - the node test
    /// "the client catalog mirrors the server catalog" reads this file and fails on any difference. Ownership is decided by
    /// the server only; this file names, colours and explains.</summary>
    public static class CosmeticCatalog
    {
        public const string DefaultTitle = "t_recruit";
        public const string DefaultFrame = "f_basic";
        public const string DefaultAvatar = "a_001";
        public const int ShowcaseSize = 3;

        private static readonly CosmeticDefinition[] Items =
        {
            C("t_recruit", CosmeticKind.Title, CosmeticRarity.Common, "Recruit", "Every commander starts here", ""),
            C("t_zombie_hunter", CosmeticKind.Title, CosmeticRarity.Common, "Zombie Hunter", "Defeat 500 zombies", "zombies>=500"),
            C("t_earth_defender", CosmeticKind.Title, CosmeticRarity.Rare, "Earth Defender", "Clear 3 campaign levels", "levelsCompleted>=3"),
            C("t_exterminator", CosmeticKind.Title, CosmeticRarity.Rare, "Exterminator", "Defeat 10,000 zombies", "zombies>=10000"),
            C("t_generous", CosmeticKind.Title, CosmeticRarity.Rare, "Generous Commander", "Send 25 energy gifts to friends", "giftsSent>=25"),
            C("t_ambassador", CosmeticKind.Title, CosmeticRarity.Epic, "Galactic Ambassador", "Have 15 friends", "friends>=15"),
            C("t_warlord", CosmeticKind.Title, CosmeticRarity.Epic, "Alien Warlord", "Reach 5,000 Combat Power", "power>=5000"),
            C("t_atlantis", CosmeticKind.Title, CosmeticRarity.Epic, "Atlantis Conqueror", "Clear 5 campaign levels", "levelsCompleted>=5"),
            C("t_annihilator", CosmeticKind.Title, CosmeticRarity.Legendary, "Annihilator", "Defeat 40,000 zombies", "zombies>=40000"),
            C("t_legend", CosmeticKind.Title, CosmeticRarity.Legendary, "Galactic Legend", "Reach the campaign Top 10", "rank>=10"),
            C("t_overlord", CosmeticKind.Title, CosmeticRarity.Mythic, "Supreme Overlord", "Reach #1 on the campaign ranking", "rank>=1"),
            // Galactic Commanders Collection v2 (owner-supplied art): S(id, kind, slot, rarity, name, currency, price). Mirror of COSMETICS in
            // galactic_social.js (node test). Slots 1-5 free, 6-10 coins, 11-20 diamonds. Frames keep their 8 legacy + 12 later ids.
            S("f_gold", CosmeticKind.Frame, 1, CosmeticRarity.Common, "Royal Gold", CosmeticCurrency.Free, 0),
            S("f_basic", CosmeticKind.Frame, 2, CosmeticRarity.Common, "Platinum", CosmeticCurrency.Free, 0),
            S("f_holo", CosmeticKind.Frame, 3, CosmeticRarity.Common, "Holographic Rainbow", CosmeticCurrency.Free, 0),
            S("f_hazard", CosmeticKind.Frame, 4, CosmeticRarity.Common, "Neon Cyber", CosmeticCurrency.Free, 0),
            S("f_inferno", CosmeticKind.Frame, 5, CosmeticRarity.Common, "Lava Fire", CosmeticCurrency.Free, 0),
            S("f_frost", CosmeticKind.Frame, 6, CosmeticRarity.Rare, "Frost Ice", CosmeticCurrency.Coin, 400),
            S("f_toxic", CosmeticKind.Frame, 7, CosmeticRarity.Rare, "Toxic Slime", CosmeticCurrency.Coin, 750),
            S("f_desert", CosmeticKind.Frame, 8, CosmeticRarity.Rare, "Leopard", CosmeticCurrency.Coin, 1200),
            S("f_jungle", CosmeticKind.Frame, 9, CosmeticRarity.Rare, "Enchanted Forest", CosmeticCurrency.Coin, 1800),
            S("f_bronze", CosmeticKind.Frame, 10, CosmeticRarity.Rare, "Candy Cane", CosmeticCurrency.Coin, 2800),
            S("f_phantom", CosmeticKind.Frame, 11, CosmeticRarity.Epic, "Halloween", CosmeticCurrency.Diamond, 50),
            S("f_dragon", CosmeticKind.Frame, 12, CosmeticRarity.Epic, "Pumpkin Flame", CosmeticCurrency.Diamond, 75),
            S("f_nebula", CosmeticKind.Frame, 13, CosmeticRarity.Epic, "Galaxy", CosmeticCurrency.Diamond, 110),
            S("f_champion", CosmeticKind.Frame, 14, CosmeticRarity.Epic, "Royal Crown", CosmeticCurrency.Diamond, 150),
            S("f_shadow", CosmeticKind.Frame, 15, CosmeticRarity.Epic, "Bone", CosmeticCurrency.Diamond, 210),
            S("f_silver", CosmeticKind.Frame, 16, CosmeticRarity.Legendary, "Circuit Technology", CosmeticCurrency.Diamond, 290),
            S("f_giver", CosmeticKind.Frame, 17, CosmeticRarity.Legendary, "Sakura Blossom", CosmeticCurrency.Diamond, 390),
            S("f_alliance", CosmeticKind.Frame, 18, CosmeticRarity.Legendary, "Ocean Guardian", CosmeticCurrency.Diamond, 530),
            S("f_genesis", CosmeticKind.Frame, 19, CosmeticRarity.Mythic, "Party Celebration", CosmeticCurrency.Diamond, 700),
            S("f_celestial", CosmeticKind.Frame, 20, CosmeticRarity.Mythic, "Diamond Celestial", CosmeticCurrency.Diamond, 950),
            S("a_001", CosmeticKind.Avatar, 1, CosmeticRarity.Common, "Green Alien", CosmeticCurrency.Free, 0),
            S("a_002", CosmeticKind.Avatar, 2, CosmeticRarity.Common, "Frankenstein Zombie", CosmeticCurrency.Free, 0),
            S("a_003", CosmeticKind.Avatar, 3, CosmeticRarity.Common, "Purple Hair Zombie", CosmeticCurrency.Free, 0),
            S("a_004", CosmeticKind.Avatar, 4, CosmeticRarity.Common, "Blue Cyber Zombie", CosmeticCurrency.Free, 0),
            S("a_005", CosmeticKind.Avatar, 5, CosmeticRarity.Common, "Pink Cyber Girl", CosmeticCurrency.Free, 0),
            S("a_006", CosmeticKind.Avatar, 6, CosmeticRarity.Rare, "Classic Zombie", CosmeticCurrency.Coin, 500),
            S("a_007", CosmeticKind.Avatar, 7, CosmeticRarity.Rare, "Witch Zombie", CosmeticCurrency.Coin, 900),
            S("a_008", CosmeticKind.Avatar, 8, CosmeticRarity.Rare, "Cyber Pirate", CosmeticCurrency.Coin, 1500),
            S("a_009", CosmeticKind.Avatar, 9, CosmeticRarity.Rare, "Silver Alien", CosmeticCurrency.Coin, 2300),
            S("a_010", CosmeticKind.Avatar, 10, CosmeticRarity.Rare, "Christmas Zombie", CosmeticCurrency.Coin, 3500),
            S("a_011", CosmeticKind.Avatar, 11, CosmeticRarity.Epic, "Frost King", CosmeticCurrency.Diamond, 60),
            S("a_012", CosmeticKind.Avatar, 12, CosmeticRarity.Epic, "Pumpkin Lord", CosmeticCurrency.Diamond, 90),
            S("a_013", CosmeticKind.Avatar, 13, CosmeticRarity.Epic, "Cyber Gamer", CosmeticCurrency.Diamond, 130),
            S("a_014", CosmeticKind.Avatar, 14, CosmeticRarity.Epic, "Cosmic Alien", CosmeticCurrency.Diamond, 180),
            S("a_015", CosmeticKind.Avatar, 15, CosmeticRarity.Epic, "Viking Warlord", CosmeticCurrency.Diamond, 250),
            S("a_016", CosmeticKind.Avatar, 16, CosmeticRarity.Legendary, "Master Chef", CosmeticCurrency.Diamond, 340),
            S("a_017", CosmeticKind.Avatar, 17, CosmeticRarity.Legendary, "Ancient Mummy", CosmeticCurrency.Diamond, 460),
            S("a_018", CosmeticKind.Avatar, 18, CosmeticRarity.Legendary, "Galaxy Astronaut", CosmeticCurrency.Diamond, 620),
            S("a_019", CosmeticKind.Avatar, 19, CosmeticRarity.Mythic, "Elite Commander", CosmeticCurrency.Diamond, 820),
            S("a_020", CosmeticKind.Avatar, 20, CosmeticRarity.Mythic, "Golden Emperor", CosmeticCurrency.Diamond, 1100),
        };

        private static readonly BadgeRule[] BadgeRules =
        {
            B("zombie_exterminator", "zombies", 500, 2500, 10000, 40000),
            B("earth_defender", "levelsCompleted", 1, 2, 3, 5),
            B("elite_commander", "level", 3, 5, 8, 12),
            B("galactic_warrior", "power", 1000, 2500, 5000, 8000),
            B("social_commander", "friends", 1, 5, 15, 30),
            B("generous_commander", "giftsSent", 5, 25, 100, 300),
        };

        public static IReadOnlyList<CosmeticDefinition> All => Items;
        public static IReadOnlyList<BadgeRule> Badges => BadgeRules;

        public static CosmeticDefinition Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < Items.Length; i++)
            {
                if (Items[i].Id == id) return Items[i];
            }

            return null;
        }

        public static void Of(CosmeticKind kind, List<CosmeticDefinition> results)
        {
            results.Clear();
            for (int i = 0; i < Items.Length; i++)
            {
                if (Items[i].Kind == kind) results.Add(Items[i]);
            }

            if (kind != CosmeticKind.Title) results.Sort((a, b) => a.Slot.CompareTo(b.Slot));
        }

        private static readonly Dictionary<string, string> Lores = new Dictionary<string, string>
        {
            { "a_001", "The classic green commander of the invasion." },
            { "a_002", "Bolted, stitched and ready to defend." },
            { "a_003", "Purple hair, zero fear." },
            { "a_004", "A cyber-wired zombie with a cool headset." },
            { "a_005", "Pink hair, cyber ears, sharp tactics." },
            { "a_006", "An old-school zombie with a big appetite." },
            { "a_007", "Brews trouble under a pointed hat." },
            { "a_008", "Eye patch, neon hair, cyber plunder." },
            { "a_009", "A silver visitor from a distant moon." },
            { "a_010", "Festive and frightening at once." },
            { "a_011", "Animated: drifting snow, crystal glints and a cold pulse." },
            { "a_012", "Animated: inner pumpkin glow, rising embers, purple aura." },
            { "a_013", "Animated: RGB headset light, equalizer beats, holo shimmer." },
            { "a_014", "Animated: orbiting stars, cosmic glow, zero-gravity float." },
            { "a_015", "Animated: lightning accents, rune glints, helmet shine." },
            { "a_016", "Animated: rising steam, golden shimmer, ingredient sparkles." },
            { "a_017", "Animated: drifting sand, glowing glyphs, relic aura." },
            { "a_018", "Animated: moving stars, visor sweep, orbital particles." },
            { "a_019", "Animated: holo scan, shades glint, orbiting tech, prestige aura." },
            { "a_020", "Animated: royal gold-violet aura, orbiting light, nebula shimmer." },
            { "f_gold", "Polished royal gold." },
            { "f_basic", "Clean platinum for every commander." },
            { "f_holo", "Rainbow holographic light." },
            { "f_hazard", "Neon cyber edges." },
            { "f_inferno", "Molten lava rock." },
            { "f_frost", "Frozen ice crystals." },
            { "f_toxic", "Dripping toxic slime." },
            { "f_desert", "Wild leopard print." },
            { "f_jungle", "Enchanted forest vines." },
            { "f_bronze", "Festive candy cane stripes." },
            { "f_phantom", "Animated: purple magic and spectral motes." },
            { "f_dragon", "Animated: rising embers and flame along the border." },
            { "f_nebula", "Animated: moving stars and nebula flow." },
            { "f_champion", "Animated: golden sweep and gemstone glints." },
            { "f_shadow", "Animated: spectral energy and bone glints." },
            { "f_silver", "Animated: energy running through circuits, sequential nodes." },
            { "f_giver", "Animated: drifting petals and rose-gold shimmer." },
            { "f_alliance", "Animated: caustic light, rising bubbles, pearl glints." },
            { "f_genesis", "Animated: floating confetti, celebration stars, iridescent shimmer." },
            { "f_celestial", "Animated: diamond glints, celestial orbit, halo and energy trails." },
        };

        internal static string LoreOf(string id) => id != null && Lores.TryGetValue(id, out string lore) ? lore : string.Empty;

        /// <summary>Legacy integer avatar id of an avatar cosmetic (a_001 = 0); -1 for unknown ids.</summary>
        public static int AvatarIndex(string id)
        {
            int index = 0;
            for (int i = 0; i < Items.Length; i++)
            {
                if (Items[i].Kind != CosmeticKind.Avatar) continue;
                if (Items[i].Id == id) return index;
                index++;
            }

            return -1;
        }

        /// <summary>Avatar cosmetic id of a legacy integer avatar id; unknown / out of range -> the default avatar.</summary>
        public static string AvatarIdOf(int index)
        {
            int n = 0;
            for (int i = 0; i < Items.Length; i++)
            {
                if (Items[i].Kind != CosmeticKind.Avatar) continue;
                if (n == index) return Items[i].Id;
                n++;
            }

            return DefaultAvatar;
        }

        /// <summary>Display name of a title id; empty for none / unknown ids (never the raw id).</summary>
        public static string TitleName(string id)
        {
            CosmeticDefinition d = Find(id);
            return d != null && d.Kind == CosmeticKind.Title ? d.Name : string.Empty;
        }

        /// <summary>Achievement ids the server can verify ("a_first_victory", "a_&lt;group&gt;_&lt;tier&gt;").</summary>
        public static bool IsShowcaseBadge(string achievementId)
        {
            if (achievementId == "a_first_victory") return true;
            for (int i = 0; i < BadgeRules.Length; i++)
            {
                string prefix = "a_" + BadgeRules[i].Group + "_";
                if (achievementId != null && achievementId.StartsWith(prefix, StringComparison.Ordinal)
                    && int.TryParse(achievementId.Substring(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out int tier)
                    && tier >= 1 && tier <= BadgeRules[i].Tiers.Length) return true;
            }

            return false;
        }

        /// <summary>The cosmetic an achievement tier unlocks: the one whose only requirement is the same stat and
        /// threshold (so both always unlock together on the server). Null when the tier unlocks none.</summary>
        public static CosmeticDefinition RewardOfAchievement(string achievementId)
        {
            for (int i = 0; i < BadgeRules.Length; i++)
            {
                BadgeRule b = BadgeRules[i];
                string prefix = "a_" + b.Group + "_";
                if (achievementId == null || !achievementId.StartsWith(prefix, StringComparison.Ordinal)) continue;
                if (!int.TryParse(achievementId.Substring(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out int tier)
                    || tier < 1 || tier > b.Tiers.Length) return null;
                string need = b.Stat + ">=" + b.Tiers[tier - 1].ToString(CultureInfo.InvariantCulture);
                for (int k = 0; k < Items.Length; k++)
                {
                    if (Items[k].Requirements == need) return Items[k];
                }

                return null;
            }

            return null;
        }

        /// <summary>0..1 towards the requirements with the server's numbers (the weakest requirement counts).</summary>
        public static float Progress(CosmeticDefinition d, CosmeticStats stats)
        {
            if (d == null || d.IsDefault) return 1f;
            if (stats == null) return 0f;
            float weakest = 1f;
            foreach (string part in d.Requirements.Split('&'))
            {
                int i = part.IndexOf(">=", StringComparison.Ordinal);
                if (i <= 0) return 0f;
                string stat = part.Substring(0, i);
                long need = long.Parse(part.Substring(i + 2), CultureInfo.InvariantCulture);
                long have = stats.Get(stat);
                float p = stat == "rank" ? (have > 0 && have <= need ? 1f : 0f) : need <= 0 ? 1f : Mathf.Clamp01(Mathf.Max(0, have) / (float)need);
                weakest = Mathf.Min(weakest, p);
            }

            return weakest;
        }

        public static Color RarityColor(CosmeticRarity rarity)
        {
            switch (rarity)
            {
                case CosmeticRarity.Rare: return new Color32(79, 168, 255, 255);
                case CosmeticRarity.Epic: return new Color32(184, 108, 255, 255);
                case CosmeticRarity.Legendary: return new Color32(255, 194, 61, 255);
                case CosmeticRarity.Mythic: return new Color32(255, 84, 122, 255);
                default: return new Color32(184, 196, 214, 255);
            }
        }

        public static string RarityName(CosmeticRarity rarity) => rarity.ToString().ToUpperInvariant();

        /// <summary>Collection cosmetic (avatar / frame). Free ones are owned by everyone; paid ones only through a settled purchase.</summary>
        private static CosmeticDefinition S(string id, CosmeticKind kind, int slot, CosmeticRarity rarity, string name, CosmeticCurrency currency, int price) =>
            new CosmeticDefinition
            {
                Id = id, Kind = kind, Slot = slot, Rarity = rarity, Name = name, Currency = currency, Price = price,
                Description = currency == CosmeticCurrency.Free ? "Free for every commander" : "Purchase in the collection",
                Requirements = currency == CosmeticCurrency.Free ? string.Empty : "purchase",
            };

        private static CosmeticDefinition C(string id, CosmeticKind kind, CosmeticRarity rarity, string name, string description, string requirements) =>
            new CosmeticDefinition { Id = id, Kind = kind, Rarity = rarity, Name = name, Description = description, Requirements = requirements };

        private static BadgeRule B(string group, string stat, params long[] tiers) => new BadgeRule { Group = group, Stat = stat, Tiers = tiers };
    }
}
