using System;
using System.Collections.Generic;
using System.Globalization;
using AlienDefense.Combat;
using AlienDefense.Towers;
using AlienDefense.UI.MainMenu;
using UnityEngine;

namespace AlienDefense.UI.Defense
{
    /// <summary>Every string the Defense tab shows, in one place. The project has no localization system yet; when
    /// one arrives these constants become its keys and nothing in the views has to change.</summary>
    public static class DefenseStrings
    {
        public const string Title = "Tower Collection";
        public const string CritDamage = "Towers Crit Damage";
        public const string CritInfo = "Every tower shot has a {0} chance to be a critical hit. A critical hit deals {1} damage: {2} base, +{3} for every permanent tower level you own.";
        public const string UpgradeCards = "Upgrade Cards";
        public const string GetCards = "Get Cards";
        public const string CoreStats = "Core Stats";
        public const string FullStats = "Full Stats";
        public const string About = "About";
        public const string AboutTower = "About tower";
        public const string LevelUp = "Level Up";
        public const string UpgradeRequirements = "Upgrade Requirements";
        public const string CombatCharacteristics = "Combat Characteristics";
        public const string NotEnoughBoth = "Not enough Coins and Upgrade Cards";
        public const string NotOwned = "Tower not owned";
        public const string UpgradeUnavailable = "Upgrade currently unavailable";
        public const string Unlock = "Unlock";
        public const string MaxLevel = "MAX LEVEL";
        public const string Max = "MAX";
        public const string LevelFormat = "Lvl. {0}";
        /// <summary>Defense popup level plate ("Level 1", shown upper case); the battle tower choice keeps LevelFormat.</summary>
        public const string LevelLabel = "Level {0}";
        public const string UpgradeBonus = "Upgrade bonus";
        public const string Locked = "Locked";
        public const string NotEnoughCoins = "Not enough Coins";
        public const string NotEnoughCards = "Not enough Upgrade Cards";
        public const string Health = "Health";
        public const string HealthBonus = "Health bonus";
        public const string ShotDamage = "Shot damage";
        public const string AttackInterval = "Attack interval";
        public const string FireRange = "Fire Range";
        public const string DamageType = "Damage type";
        public const string Target = "Target";
        public const string Burst = "Burst";
        public const string AreaRadius = "Area radius";
        public const string SlowPower = "Slow";
        public const string SlowDuration = "Slow duration";
        public const string FreezeAfter = "Freeze after";
        public const string FreezeDuration = "Freeze duration";
        public const string CritChance = "Critical chance";
        public const string CritDamageShort = "Critical damage";
        public const string TipDamageType = "The kind of damage this tower deals.";
        public const string TipTarget = "Which enemy in range this tower picks: First = closest to your base, Nearest = closest to the tower, Strongest = most health.";
        public const string TipShotDamage = "Damage of one attack when the tower is first built in a level. Permanent levels raise it; upgrading the tower inside a level raises it further.";
        public const string TipBurst = "How many barrels fire in one attack. Barrels that fire together share the shot damage.";
        public const string TipFreeze = "Hits needed on the same enemy before it freezes solid.";
        public const string TipBaseHealth = "Base health in every level. Each Base level adds {0} of the level's own value.";

        // 3D review status (locked / event towers).
        public const string Rarity = "Rarity";
        public const string HowToGet = "How to get";
        public const string Availability = "Availability";
        public const string EventStatus = "EVENT STATUS";
        public const string HowToUnlock = "HOW TO UNLOCK";
        public const string EventNotAvailable = "Event is not available";
        public const string EventComingSoon = "Event coming soon";
        public const string EventEnded = "Event has ended";
        public const string AvailableDuring = "Available during {0}";
        public const string EventDetailInactive = "Event towers cannot be upgraded while the event is inactive.";
        public const string EventShort = "{0} event";
        public const string UnlockBanner = "Unlock: {0}";
        public const string EventDetailEnded = "This event is over. It may come back later.";
        public const string GoToRewards = "Go to Rewards";
        public const string GoToEngineer = "Go to Engineer";
        public const string GoToResearch = "Go to Research";
        public const string GoToCampaign = "Go to Campaign";
        public const string LockedBanner = "LOCKED";
        public const string EventTower = "Event Tower";
        public const string UnlockWithCoins = "Unlock for {0} Coins";
        public const string UnlockWithCoinsDetail = "Tap Unlock below once you have enough Coins.";
        public const string NotUpgradableLocked = "Locked towers can be viewed but not upgraded or deployed.";
        public const string Status = "Status";
        public const string StatusActive = "Live";
        public const string StatusSoon = "Coming soon";
        public const string StatusEnded = "Ended";
        public const string AboutFallback = "More about this tower is coming soon.";

        // Mechanic towers.
        public const string AreaDamage = "Area damage";
        public const string Radius = "Radius";
        public const string DotDamage = "DOT damage";
        public const string Duration = "Duration";
        public const string ChainTargets = "Chain targets";
        public const string ChainDamage = "Chain damage";
        public const string FreezeChance = "Freeze chance";
        public const string FreezeDurationLabel = "Freeze duration";
        public const string SlowingGravity = "Slowing gravity";
        public const string PulseInterval = "Pulse interval";
        public const string PulseDamage = "Pulse damage";
        public const string MissileDamage = "Missile damage";
        public const string SplashDamage = "Splash damage";
        public const string BossBonus = "Boss bonus";
        public const string Heat = "Heat";
        public const string SeedBurst = "Seed burst";
        public const string Overcharge = "Overcharge";
        public const string FieldDuration = "Field duration";
        public const string Mastery = "Mastery Lv.{0}";
        public const string MasteryLocked = "<color=#9FB4D8>Locked</color>";
        public const string MasteryActive = "<color=#7DFF6A>Active</color>";
        public const string TipChain = "Lightning can jump to additional enemies within chain range.";
        public const string TipFreezeChance = "Chance for each attack to completely stop an enemy temporarily. Bosses break free sooner.";
        public const string TipSlowingGravity = "Reduces movement speed of enemies within the gravity field. Bosses resist half of it.";
        public const string TipBossBonus = "Deals increased damage against Boss-class enemies (mini bosses and the final boss).";
        public const string TipDot = "Damage dealt every second by the seed, for its whole duration.";
        public const string TipHeat = "Shots before the barrels overheat, then the cool-down.";
        public const string TipPulse = "Every enemy burned charges the reactor; when full it releases a Plasma Pulse.";
        public const string TipSpecial = "Every {0} attacks the tower fires its signature shot.";
        public const string TipArea = "Damage dealt to every enemy in the radius.";
        public const string TipAnnounced = "This tower is not in the game yet - its full stats arrive with it.";
    }

    /// <summary>What the review's status strip and status panel say about an entry.</summary>
    public enum DefenseEntryStatus
    {
        None = 0,          // owned tower / Base: no strip
        LockedCoins = 1,   // real tower, bought with coins (the Unlock button stays)
        LockedSource = 2,  // announced tower unlocked elsewhere (Engineer House, research, campaign, boss)
        EventActive = 3,
        EventComingSoon = 4,
        EventEnded = 5,
    }

    /// <summary>One line of a stat panel, already formatted for display.</summary>
    public struct DefenseStat
    {
        public Sprite Icon;
        public string Label;
        public string Value;
        public string Delta;
        public string Tooltip;
    }

    /// <summary>Everything the Defense tab shows about one entry (a tower or the UFO Base), read from the real
    /// definitions and progression services. Rebuilt whenever something changes; the views only display it.</summary>
    public sealed class DefenseEntry
    {
        public string Id;
        public string Title;
        public Sprite Icon;
        public Sprite TypeIcon;
        public bool IsBase;
        public bool IsUnlocked;
        public int UnlockCost;
        public int LevelIndex;
        public bool IsMaxLevel;
        public Sprite CardIcon;
        public int OwnedCoins, RequiredCoins, OwnedCards, RequiredCards;
        public MetaUpgradeResult UpgradeCheck;
        public float UpgradeBonus;
        public string About;
        public readonly List<DefenseStat> Core = new List<DefenseStat>();
        public readonly List<DefenseStat> Full = new List<DefenseStat>();
        /// <summary>Model shown in the 3D showcase (a visual-only branch). Null = the 2D icon is shown instead.</summary>
        public GameObject PreviewModel;
        public TowerPreviewSettings Preview;
        /// <summary>Element colour for the showcase's rim light (a = 0: neutral light, e.g. the Base).</summary>
        public Color PreviewAccent;
        public TowerDefinition Tower;

        /// <summary>Announced tower (event / Engineer House...): viewable, never bought or upgraded here.</summary>
        public bool IsAnnounced;
        /// <summary>Index in DefenseMetaConfig's announced cards; -1 for real entries.</summary>
        public int AnnouncedIndex = -1;
        public TowerUnlockSource UnlockSource;
        public DefenseEntryStatus Status;
        /// <summary>Short line on the strip under the level plate ("Event is not available").</summary>
        public string StatusBanner;
        public string StatusTitle;
        public string StatusRequirement;
        public string StatusDetail;
        public Color StatusAccent = Color.white;
        /// <summary>Label of the status panel's button; null = no button.</summary>
        public string StatusAction;
        public bool StatusActionEnabled;

        /// <summary>Level-up / unlock panel: only for real entries (towers and the Base).</summary>
        public bool CanProgress => !IsAnnounced;
    }

    /// <summary>Stat icons the builder hands out (assigned in the Inspector by DefenseTabBuilder).</summary>
    [Serializable]
    public sealed class DefenseStatIcons
    {
        public Sprite Damage;
        public Sprite Interval;
        public Sprite Range;
        public Sprite Target;
        public Sprite Burst;
        public Sprite Area;
        public Sprite Freeze;
        public Sprite Crit;
        public Sprite Health;
        public Sprite Bonus;

        // Galactic Defense V2 stat icons (Art/StatIconsPack/StatIcons): one sprite per stat meaning. Each falls back to the
        // shared slot above when unassigned, so an old scene still shows an icon. Assigned by AlienDefense/Setup/Defense UI 1.
        public Sprite MissileDamage;
        public Sprite SplashDamage;
        public Sprite ChainDamage;
        public Sprite ChainTargets;
        public Sprite DotDamage;
        public Sprite Radius;
        public Sprite Duration;
        public Sprite FieldDuration;
        public Sprite PulseInterval;
        public Sprite FreezeChance;
        public Sprite FreezeDuration;
        public Sprite SlowingGravity;
        public Sprite CritDamage;
        public Sprite HealthBonus;
        public Sprite LargestCrowd;
        public Sprite Blast;
        public Sprite Mastery;

        /// <summary>The specific icon when assigned, otherwise the shared fallback slot.</summary>
        public static Sprite Or(Sprite specific, Sprite fallback) => specific != null ? specific : fallback;
    }

    /// <summary>Turns tower / base data into display stats. No tower is special-cased by name: what a tower shows
    /// follows from its TowerDefinition (attack behaviour, status effect, splash radius, levels).</summary>
    public static class DefenseStatBuilder
    {
        public static string Number(float value)
        {
            if (value >= 1000f)
            {
                return CurrencyFormatter.Format((long)Mathf.Round(value));
            }

            return Mathf.Abs(value - Mathf.Round(value)) < 0.005f
                ? Mathf.RoundToInt(value).ToString(CultureInfo.InvariantCulture)
                : value.ToString("0.##", CultureInfo.InvariantCulture);
        }

        public static string Percent(float fraction)
        {
            return Number(fraction * 100f) + "%";
        }

        public static string Seconds(float seconds)
        {
            return Number(seconds) + "s";
        }

        private static string Delta(float current, float next, Func<float, string> format, bool lowerIsBetter = false)
        {
            float change = next - current;
            if (Mathf.Abs(change) < 0.005f)
            {
                return null;
            }

            return (change > 0f ? "+" : "-") + format(Mathf.Abs(change));
        }

        public static string TargetName(TargetingMode mode)
        {
            switch (mode)
            {
                case TargetingMode.Closest: return "Nearest";
                case TargetingMode.Strongest: return "Highest HP";
                case TargetingMode.LargestCrowd: return "Largest Crowd";
                case TargetingMode.BossFocus: return "Boss Focus";
                case TargetingMode.Smart: return "Smart";
                default: return "First";
            }
        }

        /// <summary>Fills Core and Full for a tower at <paramref name="levelIndex"/> (deltas vs the next level, if any).</summary>
        public static void BuildTower(DefenseEntry entry, TowerDefinition tower, int levelIndex, DefenseMetaConfig config,
            float critDamage, DefenseStatIcons icons)
        {
            entry.Core.Clear();
            entry.Full.Clear();
            if (tower == null || tower.LevelCount <= 0)
            {
                return;
            }

            if (tower.HasMechanics)
            {
                BuildMechanic(entry, tower, levelIndex, config, critDamage, icons);
                return;
            }

            // The permanent level only multiplies shot damage. Everything is quoted for the tower as it is first built
            // in a level (its lowest in-level level); in-level upgrades then raise the stats on top, as always.
            TowerLevelData now = tower.GetLevel(0);
            TowerLevelData next = null; // nothing but damage changes with the permanent level
            float multiplier = config != null ? config.GetTowerDamageMultiplier(levelIndex) : 1f;
            float shot = now.Damage * multiplier;
            bool canGrow = entry.IsUnlocked && !entry.IsMaxLevel && config != null;

            var damage = new DefenseStat
            {
                Icon = icons.Damage, Label = DefenseStrings.ShotDamage, Value = Number(shot),
                Delta = canGrow ? Delta(shot, now.Damage * config.GetTowerDamageMultiplier(levelIndex + 1), Number) : null,
                Tooltip = DefenseStrings.TipShotDamage,
            };
            var interval = new DefenseStat
            {
                Icon = icons.Interval, Label = DefenseStrings.AttackInterval, Value = Seconds(1f / now.AttacksPerSecond),
                Delta = next != null ? Delta(1f / now.AttacksPerSecond, 1f / next.AttacksPerSecond, Seconds) : null,
            };
            var range = new DefenseStat
            {
                Icon = icons.Range, Label = DefenseStrings.FireRange, Value = Number(now.Range),
                Delta = next != null ? Delta(now.Range, next.Range, Number) : null,
            };

            entry.Full.Add(new DefenseStat { Icon = entry.TypeIcon, Label = DefenseStrings.DamageType, Value = tower.DamageTypeLabel, Tooltip = DefenseStrings.TipDamageType });
            entry.Full.Add(new DefenseStat { Icon = tower.DefaultTargetingMode == TargetingMode.LargestCrowd ? DefenseStatIcons.Or(icons.LargestCrowd, icons.Target) : icons.Target, Label = DefenseStrings.Target, Value = TargetName(tower.DefaultTargetingMode), Tooltip = DefenseStrings.TipTarget });
            entry.Full.Add(damage);
            entry.Full.Add(interval);

            StatusEffectDefinition status = tower.AttackBehavior == TowerAttackBehavior.Status ? tower.StatusEffectOnHit : null;
            if (tower.AttackBehavior == TowerAttackBehavior.Splash && tower.SplashRadius > 0f)
            {
                entry.Full.Add(new DefenseStat { Icon = DefenseStatIcons.Or(icons.Radius, icons.Area), Label = DefenseStrings.AreaRadius, Value = Number(tower.SplashRadius) });
            }

            if (status != null)
            {
                if (status.Type == StatusEffectType.Slow)
                {
                    entry.Full.Add(new DefenseStat { Icon = icons.Freeze, Label = DefenseStrings.SlowPower, Value = Percent(status.Magnitude) });
                    entry.Full.Add(new DefenseStat { Icon = DefenseStatIcons.Or(icons.FreezeDuration, icons.Freeze), Label = DefenseStrings.SlowDuration, Value = Seconds(status.Duration) });
                }

                StatusEffectDefinition proc = status.ProcEffect;
                if (proc != null && proc.Type == StatusEffectType.Stun)
                {
                    string hits = status.ProcMinHits == status.ProcMaxHits
                        ? status.ProcMinHits + " hits"
                        : status.ProcMinHits + "-" + status.ProcMaxHits + " hits";
                    entry.Full.Add(new DefenseStat { Icon = DefenseStatIcons.Or(icons.FreezeChance, icons.Freeze), Label = DefenseStrings.FreezeAfter, Value = hits, Tooltip = DefenseStrings.TipFreeze });
                    entry.Full.Add(new DefenseStat { Icon = DefenseStatIcons.Or(icons.FreezeDuration, icons.Freeze), Label = DefenseStrings.FreezeDuration, Value = Seconds(proc.Duration) });
                }
            }

            entry.Full.Add(new DefenseStat
            {
                Icon = icons.Burst, Label = DefenseStrings.Burst, Value = now.ActiveMuzzles.ToString(CultureInfo.InvariantCulture),
                Delta = next != null && next.ActiveMuzzles != now.ActiveMuzzles ? "+" + (next.ActiveMuzzles - now.ActiveMuzzles) : null,
                Tooltip = DefenseStrings.TipBurst,
            });
            entry.Full.Add(range);
            if (config != null)
            {
                entry.Full.Add(new DefenseStat { Icon = icons.Crit, Label = DefenseStrings.CritChance, Value = Percent(config.CritChance) });
                entry.Full.Add(new DefenseStat { Icon = DefenseStatIcons.Or(icons.CritDamage, icons.Crit), Label = DefenseStrings.CritDamageShort, Value = Percent(critDamage) });
            }

            // Core: the two numbers that define the tower. A status tower leads with what its effect does.
            entry.Core.Add(damage);
            if (status != null && status.ProcEffect != null && status.ProcEffect.Type == StatusEffectType.Stun)
            {
                entry.Core.Add(interval);
                entry.Core.Add(new DefenseStat { Icon = icons.Freeze, Label = DefenseStrings.SlowPower, Value = Percent(status.Magnitude) });
                entry.Core.Add(new DefenseStat { Icon = DefenseStatIcons.Or(icons.FreezeDuration, icons.Freeze), Label = DefenseStrings.FreezeDuration, Value = Seconds(status.ProcEffect.Duration) });
            }
            else if (tower.AttackBehavior == TowerAttackBehavior.Splash)
            {
                entry.Core.Add(interval);
            }
            else
            {
                entry.Core.Add(range);
            }
        }

        /// <summary>Core and Full for a mechanic tower, chosen from its data (never by name): the three numbers that
        /// define how it fights on Core, every relevant line on Full (no empty rows), mastery perks last. Numbers are
        /// the tower as first built in a level at the player's permanent level - the same ones the level uses.</summary>
        private static void BuildMechanic(DefenseEntry entry, TowerDefinition tower, int levelIndex, DefenseMetaConfig config,
            float critDamage, DefenseStatIcons icons)
        {
            TowerMechanics m = tower.Mechanics;
            TowerLevelData now = tower.GetLevel(0);
            float damage = now.Damage * tower.GetPermanentDamageMultiplier(levelIndex, config);
            bool canGrow = entry.IsUnlocked && !entry.IsMaxLevel && config != null;
            string damageDelta = canGrow ? Delta(damage, now.Damage * tower.GetPermanentDamageMultiplier(levelIndex + 1, config), Number) : null;
            float interval = 1f / (now.AttacksPerSecond * m.GetAttackSpeedMultiplier(levelIndex));
            float range = now.Range * m.GetRangeMultiplier(levelIndex);
            float crit = m.CritChance >= 0f ? m.CritChance : config != null ? config.CritChance : 0f;
            bool hasSpecial = m.TryGetSpecial(out TowerShotStep special, out int cycleLength);
            string specialName = string.IsNullOrEmpty(m.SpecialName) ? "Special" : m.SpecialName;

            var shot = new DefenseStat { Icon = icons.Damage, Label = DefenseStrings.ShotDamage, Value = Number(damage), Delta = damageDelta, Tooltip = DefenseStrings.TipShotDamage };
            var speed = new DefenseStat { Icon = icons.Interval, Label = DefenseStrings.AttackInterval, Value = Seconds(interval) };
            var reach = new DefenseStat { Icon = m.Kind == TowerMechanicKind.Aura ? DefenseStatIcons.Or(icons.Radius, icons.Range) : icons.Range, Label = m.Kind == TowerMechanicKind.Aura ? DefenseStrings.Radius : DefenseStrings.FireRange, Value = Number(range) };
            var type = new DefenseStat { Icon = entry.TypeIcon, Label = DefenseStrings.DamageType, Value = string.IsNullOrEmpty(tower.DamageTypeLabel) ? m.DamageType.ToString() : tower.DamageTypeLabel, Tooltip = DefenseStrings.TipDamageType };
            var target = new DefenseStat { Icon = tower.DefaultTargetingMode == TargetingMode.LargestCrowd ? DefenseStatIcons.Or(icons.LargestCrowd, icons.Target) : icons.Target, Label = DefenseStrings.Target, Value = m.Kind == TowerMechanicKind.Aura ? "All in Radius" : TargetName(tower.DefaultTargetingMode), Tooltip = DefenseStrings.TipTarget };

            entry.Full.Add(type);
            entry.Full.Add(target);
            switch (m.Kind)
            {
                case TowerMechanicKind.Field:
                {
                    float perSecond = damage / Mathf.Max(0.05f, m.FieldTick);
                    float radius = m.FieldRadius * (1f + m.GetPerk(TowerPerkKind.FieldRadius, levelIndex));
                    float slow = m.FieldStatus != null ? 1f - m.FieldStatus.Magnitude : 0f;
                    var area = new DefenseStat { Icon = icons.Area, Label = DefenseStrings.AreaDamage, Value = Number(perSecond) + "/s", Tooltip = DefenseStrings.TipArea };
                    var gravity = new DefenseStat { Icon = DefenseStatIcons.Or(icons.SlowingGravity, icons.Freeze), Label = DefenseStrings.SlowingGravity, Value = "-" + Percent(slow), Tooltip = DefenseStrings.TipSlowingGravity };
                    var size = new DefenseStat { Icon = DefenseStatIcons.Or(icons.Radius, icons.Area), Label = DefenseStrings.Radius, Value = Number(radius) };
                    entry.Core.Add(area);
                    entry.Core.Add(gravity);
                    entry.Core.Add(size);
                    entry.Full.Add(area);
                    entry.Full.Add(gravity);
                    entry.Full.Add(size);
                    entry.Full.Add(new DefenseStat { Icon = DefenseStatIcons.Or(icons.FieldDuration, icons.Interval), Label = DefenseStrings.FieldDuration, Value = Seconds(m.FieldDuration) });
                    entry.Full.Add(speed);
                    entry.Full.Add(reach);
                    break;
                }

                case TowerMechanicKind.Aura:
                {
                    float perSecond = damage * now.AttacksPerSecond * m.GetAttackSpeedMultiplier(levelIndex);
                    float cooldown = Mathf.Max(0.5f, m.PulseCooldown - m.GetPerk(TowerPerkKind.PulseCooldown, levelIndex));
                    var area = new DefenseStat { Icon = icons.Area, Label = DefenseStrings.AreaDamage, Value = Number(perSecond) + "/s", Tooltip = DefenseStrings.TipArea };
                    var pulse = new DefenseStat { Icon = DefenseStatIcons.Or(icons.PulseInterval, icons.Interval), Label = DefenseStrings.PulseInterval, Value = Seconds(cooldown), Tooltip = DefenseStrings.TipPulse };
                    entry.Core.Add(area);
                    entry.Core.Add(pulse);
                    entry.Core.Add(reach);
                    entry.Full.Add(area);
                    entry.Full.Add(new DefenseStat { Icon = DefenseStatIcons.Or(icons.Blast, icons.Burst), Label = DefenseStrings.PulseDamage, Value = Number(damage * m.PulseDamageMultiplier), Tooltip = DefenseStrings.TipPulse });
                    entry.Full.Add(pulse);
                    entry.Full.Add(reach);
                    break;
                }

                case TowerMechanicKind.Chain:
                {
                    float firstJump = m.ChainMultipliers != null && m.ChainMultipliers.Length > 0 ? m.ChainMultipliers[0] : 0.5f;
                    int targets = m.ChainTargets + Mathf.RoundToInt(m.GetPerk(TowerPerkKind.ChainTargets, levelIndex));
                    var chainCount = new DefenseStat { Icon = DefenseStatIcons.Or(icons.ChainTargets, icons.Burst), Label = DefenseStrings.ChainTargets, Value = targets.ToString(CultureInfo.InvariantCulture), Tooltip = DefenseStrings.TipChain };
                    var chainDamage = new DefenseStat { Icon = DefenseStatIcons.Or(icons.ChainDamage, icons.Burst), Label = DefenseStrings.ChainDamage, Value = Number(damage * firstJump), Tooltip = DefenseStrings.TipChain };
                    entry.Core.Add(shot);
                    entry.Core.Add(hasSpecial ? chainDamage : chainCount);
                    entry.Core.Add(speed);
                    entry.Full.Add(shot);
                    entry.Full.Add(speed);
                    entry.Full.Add(chainCount);
                    entry.Full.Add(chainDamage);
                    if (m.OverchargeChance > 0f)
                    {
                        entry.Full.Add(new DefenseStat { Icon = DefenseStatIcons.Or(icons.ChainDamage, icons.Bonus), Label = DefenseStrings.Overcharge, Value = Percent(m.OverchargeChance) });
                    }

                    entry.Full.Add(reach);
                    break;
                }

                default:
                {
                    float splashRadius = m.SplashRadius;
                    if (m.DotStatus != null)
                    {
                        float perSecond = damage * m.DotFractionPerTick / Mathf.Max(0.05f, m.DotStatus.TickInterval);
                        var dot = new DefenseStat { Icon = DefenseStatIcons.Or(icons.DotDamage, icons.Burst), Label = DefenseStrings.DotDamage, Value = Number(perSecond) + "/s", Tooltip = DefenseStrings.TipDot };
                        var duration = new DefenseStat { Icon = DefenseStatIcons.Or(icons.Duration, icons.Interval), Label = DefenseStrings.Duration, Value = Seconds(m.DotStatus.Duration) };
                        entry.Core.Add(shot);
                        entry.Core.Add(dot);
                        entry.Core.Add(duration);
                        entry.Full.Add(shot);
                        entry.Full.Add(speed);
                        entry.Full.Add(dot);
                        entry.Full.Add(duration);
                        if (m.DeathBurstFraction > 0f)
                        {
                            entry.Full.Add(new DefenseStat { Icon = DefenseStatIcons.Or(icons.SplashDamage, icons.Area), Label = DefenseStrings.SeedBurst, Value = Number(damage * m.DeathBurstFraction * (1f + m.GetPerk(TowerPerkKind.DeathBurst, levelIndex))) });
                        }
                    }
                    else if (m.FreezeStatus != null)
                    {
                        float freezeTime = m.FreezeStatus.Duration + m.GetPerk(TowerPerkKind.FreezeDuration, levelIndex);
                        var chance = new DefenseStat { Icon = DefenseStatIcons.Or(icons.FreezeChance, icons.Freeze), Label = DefenseStrings.FreezeChance, Value = Percent(m.FreezeChance), Tooltip = DefenseStrings.TipFreezeChance };
                        var length = new DefenseStat { Icon = DefenseStatIcons.Or(icons.FreezeDuration, icons.Freeze), Label = DefenseStrings.FreezeDurationLabel, Value = Seconds(freezeTime) };
                        entry.Core.Add(shot);
                        entry.Core.Add(chance);
                        entry.Core.Add(length);
                        entry.Full.Add(shot);
                        entry.Full.Add(speed);
                        entry.Full.Add(chance);
                        entry.Full.Add(length);
                        if (m.HitStatus != null && m.HitStatus.Type == StatusEffectType.Slow)
                        {
                            entry.Full.Add(new DefenseStat { Icon = icons.Freeze, Label = DefenseStrings.SlowPower, Value = Percent(1f - m.HitStatus.Magnitude) });
                        }
                    }
                    else if (m.AreaStatus != null && splashRadius > 0f)
                    {
                        var area = new DefenseStat { Icon = icons.Area, Label = DefenseStrings.AreaDamage, Value = Number(damage), Delta = damageDelta, Tooltip = DefenseStrings.TipArea };
                        var size = new DefenseStat { Icon = DefenseStatIcons.Or(icons.Radius, icons.Area), Label = DefenseStrings.Radius, Value = Number(splashRadius) };
                        entry.Core.Add(area);
                        entry.Core.Add(speed);
                        entry.Core.Add(size);
                        entry.Full.Add(area);
                        entry.Full.Add(speed);
                        entry.Full.Add(size);
                        if (m.AreaStatus.Type == StatusEffectType.Slow)
                        {
                            entry.Full.Add(new DefenseStat { Icon = icons.Freeze, Label = DefenseStrings.SlowPower, Value = Percent(1f - m.AreaStatus.Magnitude) });
                        }
                    }
                    else if (m.BossBonus > 0f)
                    {
                        float splash = m.SplashFraction > 0f ? damage * m.SplashFraction : 0f;
                        var missile = new DefenseStat { Icon = DefenseStatIcons.Or(icons.MissileDamage, icons.Damage), Label = DefenseStrings.MissileDamage, Value = Number(damage), Delta = damageDelta, Tooltip = DefenseStrings.TipShotDamage };
                        var splashStat = new DefenseStat { Icon = DefenseStatIcons.Or(icons.SplashDamage, icons.Area), Label = DefenseStrings.SplashDamage, Value = Number(splash) };
                        entry.Core.Add(missile);
                        entry.Core.Add(splashStat);
                        entry.Core.Add(speed);
                        entry.Full.Add(missile);
                        entry.Full.Add(splashStat);
                        entry.Full.Add(new DefenseStat { Icon = DefenseStatIcons.Or(icons.Radius, icons.Area), Label = DefenseStrings.AreaRadius, Value = Number(splashRadius) });
                        entry.Full.Add(speed);
                    }
                    else if (hasSpecial)
                    {
                        var blast = new DefenseStat
                        {
                            Icon = DefenseStatIcons.Or(icons.Blast, icons.Burst), Label = specialName, Value = Number(damage * special.DamageMultiplier),
                            Tooltip = string.Format(CultureInfo.InvariantCulture, DefenseStrings.TipSpecial, cycleLength),
                        };
                        entry.Core.Add(shot);
                        entry.Core.Add(blast);
                        entry.Core.Add(speed);
                        entry.Full.Add(shot);
                        entry.Full.Add(blast);
                        entry.Full.Add(speed);
                        if (splashRadius > 0f)
                        {
                            entry.Full.Add(new DefenseStat { Icon = DefenseStatIcons.Or(icons.Radius, icons.Area), Label = DefenseStrings.AreaRadius, Value = Number(splashRadius * special.RadiusMultiplier) });
                        }
                    }
                    else
                    {
                        entry.Core.Add(shot);
                        entry.Core.Add(speed);
                        entry.Core.Add(reach);
                        entry.Full.Add(shot);
                        entry.Full.Add(speed);
                    }

                    if (m.BurstShots > 0)
                    {
                        entry.Full.Add(new DefenseStat
                        {
                            Icon = icons.Burst, Label = DefenseStrings.Heat,
                            Value = Mathf.RoundToInt(m.BurstShots * (1f + m.GetPerk(TowerPerkKind.BurstShots, levelIndex))) + " / " +
                                    Seconds(m.BurstCooldown * (1f - m.GetPerk(TowerPerkKind.BurstCooldown, levelIndex))),
                            Tooltip = DefenseStrings.TipHeat,
                        });
                    }

                    if (!entry.Core.Contains(reach))
                    {
                        entry.Full.Add(reach);
                    }

                    break;
                }
            }

            if (hasSpecial && m.Kind != TowerMechanicKind.Projectile)
            {
                entry.Full.Add(new DefenseStat
                {
                    Icon = DefenseStatIcons.Or(icons.Blast, icons.Burst), Label = specialName, Value = Number(damage * special.DamageMultiplier),
                    Tooltip = string.Format(CultureInfo.InvariantCulture, DefenseStrings.TipSpecial, cycleLength),
                });
            }

            if (m.BossBonus > 0f)
            {
                entry.Full.Add(new DefenseStat { Icon = icons.Bonus, Label = DefenseStrings.BossBonus, Value = "+" + Percent(m.BossBonus + m.GetPerk(TowerPerkKind.BossBonus, levelIndex)), Tooltip = DefenseStrings.TipBossBonus });
            }

            entry.Full.Add(new DefenseStat { Icon = icons.Crit, Label = DefenseStrings.CritChance, Value = Percent(crit) });
            entry.Full.Add(new DefenseStat { Icon = DefenseStatIcons.Or(icons.CritDamage, icons.Crit), Label = DefenseStrings.CritDamageShort, Value = Percent(critDamage) });

            if (m.Perks != null)
            {
                for (int i = 0; i < m.Perks.Length; i++)
                {
                    TowerPerk perk = m.Perks[i];
                    if (string.IsNullOrEmpty(perk.Label))
                    {
                        continue;
                    }

                    bool active = levelIndex + 1 >= perk.Level;
                    entry.Full.Add(new DefenseStat
                    {
                        Icon = DefenseStatIcons.Or(icons.Mastery, icons.Bonus),
                        Label = string.Format(CultureInfo.InvariantCulture, DefenseStrings.Mastery, perk.Level),
                        Value = active ? DefenseStrings.MasteryActive : DefenseStrings.MasteryLocked,
                        Tooltip = perk.Label,
                    });
                }
            }
        }

        /// <summary>Fills Core and Full for the UFO Base.</summary>
        public static void BuildBase(DefenseEntry entry, BaseDefenseUpgradeService service, DefenseMetaConfig config,
            int referenceHealth, DefenseStatIcons icons)
        {
            entry.Core.Clear();
            entry.Full.Clear();
            int level = service.CurrentLevelIndex;
            int health = service.ApplyAtLevel(referenceHealth, level);
            string healthDelta = service.IsMaxLevel ? null : "+" + Number(service.ApplyAtLevel(referenceHealth, level + 1) - health);
            float bonus = config.GetBaseHealthMultiplier(level) - 1f;
            float nextBonus = config.GetBaseHealthMultiplier(level + 1) - 1f;

            var healthStat = new DefenseStat
            {
                Icon = icons.Health, Label = DefenseStrings.Health, Value = Number(health), Delta = healthDelta,
                Tooltip = string.Format(CultureInfo.InvariantCulture, DefenseStrings.TipBaseHealth, Percent(config.BaseHealthBonusPerLevel)),
            };
            var bonusStat = new DefenseStat
            {
                Icon = DefenseStatIcons.Or(icons.HealthBonus, icons.Bonus), Label = DefenseStrings.HealthBonus, Value = "+" + Percent(bonus),
                Delta = service.IsMaxLevel ? null : "+" + Percent(nextBonus - bonus),
            };
            entry.Core.Add(healthStat);
            entry.Core.Add(bonusStat);
            entry.Full.Add(healthStat);
            entry.Full.Add(bonusStat);
        }

        public static string ElementName(TowerElement element)
        {
            return element.ToString();
        }

        /// <summary>Fills Core and Full for an announced tower: only facts the card data really holds (damage type,
        /// rarity, how to get it, event status) plus any designer-entered ShowcaseStat lines. No invented numbers.</summary>
        public static void BuildAnnounced(DefenseEntry entry, DefenseMetaConfig.ComingSoonCard card, string howToGet,
            Sprite sourceIcon, DefenseStatIcons icons)
        {
            entry.Core.Clear();
            entry.Full.Clear();
            var damageType = new DefenseStat
            {
                Icon = entry.TypeIcon, Label = DefenseStrings.DamageType, Value = ElementName(card.Element), Tooltip = DefenseStrings.TipDamageType,
            };
            var rarity = new DefenseStat { Icon = icons.Crit, Label = DefenseStrings.Rarity, Value = card.Rarity.ToString() };
            var source = new DefenseStat { Icon = sourceIcon, Label = DefenseStrings.HowToGet, Value = howToGet, Tooltip = DefenseStrings.TipAnnounced };

            entry.Full.Add(damageType);
            entry.Full.Add(rarity);
            entry.Full.Add(source);
            bool isEvent = card.IsEvent || card.UnlockSource == TowerUnlockSource.Event;
            if (isEvent)
            {
                string state = card.EventState == TowerEventState.ComingSoon ? DefenseStrings.StatusSoon
                    : card.EventState == TowerEventState.Ended ? DefenseStrings.StatusEnded
                    : DefenseStrings.StatusActive;
                entry.Full.Add(new DefenseStat { Icon = DefenseStatIcons.Or(icons.Duration, icons.Interval), Label = DefenseStrings.Status, Value = state });
            }

            entry.Core.Add(damageType);
            entry.Core.Add(rarity);
            if (card.Stats != null)
            {
                for (int i = 0; i < card.Stats.Length; i++)
                {
                    DefenseMetaConfig.ShowcaseStat line = card.Stats[i];
                    if (string.IsNullOrEmpty(line.Label))
                    {
                        continue;
                    }

                    var stat = new DefenseStat { Icon = line.Icon, Label = line.Label, Value = line.Value, Tooltip = line.Tooltip };
                    entry.Full.Add(stat);
                    if (line.Core && entry.Core.Count < 4)
                    {
                        entry.Core.Add(stat);
                    }
                }
            }

            if (entry.Core.Count < 3)
            {
                entry.Core.Add(source);
            }
        }
    }
}
