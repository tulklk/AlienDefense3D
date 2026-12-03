using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using AlienDefense.Combat;
using AlienDefense.Towers;
using AlienDefense.Vfx;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AlienDefense.EditorTools.TowerModels
{
    /// <summary>"AlienDefense/Setup/39. Build Playable Collection Towers": turns the 10 showcase towers into real,
    /// buildable towers. Re-runnable (assets are updated in place, GUIDs kept):
    /// status effects, tinted projectile / VFX variants, an additive line material, one gameplay prefab per tower
    /// (Tower_Blaster's component stack + the showcase model, aim pivot and fire points), one TowerDefinition per tower
    /// with the balanced stats and its mechanic block, and the DefenseMetaConfig links (card -> tower, rarity, the
    /// TEMPORARY test unlock switched on). Numbers are documented in TowerBalanceReport (menu AlienDefense/Tower
    /// Balance Report), baseline = Blaster Lv1 (20 damage / 1.0 s = 20 DPS, range 8).</summary>
    public static class PlayableTowerBuilder
    {
        private const string DataFolder = "Assets/_Game/Data/Towers/Collection";
        private const string StatusFolder = "Assets/_Game/Data/StatusEffects/Collection";
        private const string ProjectileDataFolder = "Assets/_Game/Data/Projectiles/Collection";
        private const string VfxDataFolder = "Assets/_Game/Data/Vfx/Collection";
        private const string ProjectilePrefabFolder = "Assets/_Game/Prefabs/Projectiles/Collection";
        private const string VfxPrefabFolder = "Assets/_Game/Prefabs/Vfx/Collection";
        private const string TowerPrefabFolder = "Assets/_Game/Prefabs/Towers/Collection";
        private const string MaterialFolder = "Assets/_Game/Materials/Towers/Collection";
        private const string TemplatePrefab = "Assets/_Game/Prefabs/Towers/Tower_Blaster.prefab";
        private const string ConfigPath = "Assets/_Game/Data/Towers/DefenseMetaConfig.asset";
        private const float ModelSize = 1.45f; // Blaster stands ~1.4 m tall

        private static readonly StringBuilder Report = new StringBuilder();

        [MenuItem("AlienDefense/Setup/39. Build Playable Collection Towers")]
        public static void BuildFromMenu()
        {
            Debug.Log(Build());
        }

        public static string Build()
        {
            if (EditorApplication.isPlaying)
            {
                return "[PlayableTowerBuilder] Stop Play mode first.";
            }

            Report.Clear();
            Report.AppendLine("[PlayableTowerBuilder]");
            foreach (string folder in new[] { DataFolder, StatusFolder, ProjectileDataFolder, VfxDataFolder, ProjectilePrefabFolder, VfxPrefabFolder, TowerPrefabFolder, MaterialFolder })
            {
                EnsureFolder(folder);
            }

            Material line = EnsureLineMaterial();
            var a = new Assets();
            BuildVfx(a);
            BuildStatuses(a);
            BuildProjectiles(a);

            var built = new List<TowerDefinition>();
            foreach (Spec spec in Specs(a))
            {
                built.Add(BuildTower(spec, line));
            }

            LinkCards(built);
            AssetDatabase.SaveAssets();
            // The combat VFX pass (menu 45) owns the towers' muzzle / impact / status visuals - re-apply it so this
            // rebuild does not fall back to the old recoloured template effects.
            TowerVfx.TowerCombatVfxBuilder.Run();
            Report.AppendLine("Done: " + built.Count + " playable towers. Test unlock ON (DefenseMetaConfig > Testing).");
            return Report.ToString();
        }

        // ================================================================== shared assets

        private sealed class Assets
        {
            public VfxDefinition Hit, MortarImpact, Rocket, Muzzle, MuzzleMortar, IceHit;
            public VfxDefinition Soul, Bloom, Electric, Gravity, Plasma, OmegaBlast, QuantumBlast, OmegaMuzzle, GatlingMuzzle, GatlingHit;
            public StatusEffectDefinition SoulSlow, CryoChill, CryoFreeze, CryoFreezeMastery, TeslaShock, GravitySlow, PlasmaSlow, BloomSeed, BloomSpread;
            public ProjectileDefinition Gatling, BloomShot, Cryo, Pumpkin, Quantum, Omega, OmegaOrb;
        }

        private static void BuildVfx(Assets a)
        {
            a.Hit = LoadVfx("VfxDefinition_Vfx_ProjectileHit");
            a.MortarImpact = LoadVfx("VfxDefinition_Vfx_MortarImpact");
            a.Rocket = LoadVfx("VfxDefinition_Vfx_RocketExplosion");
            a.Muzzle = LoadVfx("VfxDefinition_Vfx_MuzzleFlash");
            a.MuzzleMortar = LoadVfx("VfxDefinition_Vfx_MuzzleFlash_Mortar");
            a.IceHit = LoadVfx("VfxDefinition_Vfx_IceHit");

            // Every variant starts from the textured cartoon effects (the plain Vfx_ProjectileHit / Vfx_MuzzleFlash
            // materials have no texture and draw square particles).
            a.Soul = VfxVariant(a.MortarImpact, "SoulExplosion", C(0xB85CFF), C(0xFF8A2A), 1.1f);
            a.Bloom = VfxVariant(a.MortarImpact, "BloomBurst", C(0x5CFF7A), C(0x5CFFE6), 0.6f);
            a.Electric = VfxVariant(a.MortarImpact, "ElectricHit", C(0x7FEFFF), Color.white, 0.4f);
            a.Gravity = VfxVariant(a.MortarImpact, "GravityBurst", C(0xFF3FBF), C(0x8A4DFF), 0.9f);
            a.Plasma = VfxVariant(a.MortarImpact, "PlasmaPulse", C(0x4FE6FF), C(0xB85CFF), 1.0f);
            a.OmegaBlast = VfxVariant(a.Rocket, "OmegaBlast", C(0xFFC23C), C(0x5CEBFF), 1.0f);
            a.QuantumBlast = VfxVariant(a.Rocket, "QuantumBlast", C(0xBFE0FF), Color.white, 1.15f);
            a.OmegaMuzzle = VfxVariant(a.MuzzleMortar, "OmegaMuzzle", C(0x5CEBFF), Color.white, 0.8f);
            a.GatlingMuzzle = VfxVariant(a.MuzzleMortar, "GatlingMuzzle", C(0xFFD84A), C(0xFFF2B0), 0.45f);
            a.GatlingHit = VfxVariant(a.MortarImpact, "GatlingHit", C(0xFFD84A), C(0xFF8A2A), 0.25f);
        }

        private static void BuildStatuses(Assets a)
        {
            var iceStun = AssetDatabase.LoadAssetAtPath<StatusEffectDefinition>("Assets/_Game/Data/StatusEffects/StatusEffect_IceStun.asset");
            GameObject iceVisual = iceStun != null ? iceStun.AttachedVfxPrefab : null;

            a.SoulSlow = Status("SE_PumpkinSoulSlow", "Soul Slow", StatusEffectType.Slow, 1.5f, 0.8f, C(0xB85CFF));
            a.CryoFreeze = Status("SE_CryoFreeze", "Deep Freeze", StatusEffectType.Stun, 1.0f, 0f, C(0x9FE6FF), iceVisual, immunity: 1f);
            a.CryoFreezeMastery = Status("SE_CryoFreezeMastery", "Deep Freeze (Mastery)", StatusEffectType.Stun, 1.0f, 0f, C(0x9FE6FF), iceVisual, immunity: 1f, damageTaken: 1.1f);
            a.CryoChill = Status("SE_CryoChill", "Cryo Chill", StatusEffectType.Slow, 2.0f, 0.72f, C(0x9FE6FF), proc: a.CryoFreeze, procHits: 4, procCooldown: 1f);
            a.TeslaShock = Status("SE_TeslaShock", "Supercharge Shock", StatusEffectType.Stun, 0.35f, 0f, C(0x7FEFFF), immunity: 0.5f);
            a.GravitySlow = Status("SE_SingularityGravity", "Slowing Gravity", StatusEffectType.Slow, 0.7f, 0.65f, C(0xFF3FBF));
            a.PlasmaSlow = Status("SE_PlasmaPulseSlow", "Plasma Slow", StatusEffectType.Slow, 1.0f, 0.85f, C(0x4FE6FF));
            a.BloomSeed = Status("SE_BloomSeed", "Bloom Seed", StatusEffectType.Burn, 4f, 1f, C(0x5CFF7A), tick: 1f);
            a.BloomSpread = Status("SE_BloomSeedSpread", "Bloom Seed (spread)", StatusEffectType.Burn, 4f, 1f, C(0x5CFFE6), tick: 1f);
        }

        private static void BuildProjectiles(Assets a)
        {
            const string blaster = "Assets/_Game/Prefabs/Projectiles/Projectile_Blaster.prefab";
            const string mortar = "Assets/_Game/Prefabs/Projectiles/Projectile_Mortar.prefab";
            const string rocket = "Assets/_Game/Prefabs/Projectiles/Projectile_Rocket.prefab";
            const string ice = "Assets/_Game/Prefabs/Projectiles/Projectile_IceLance.prefab";

            a.Gatling = Projectile("Gatling", ProjectileVariant(blaster, "Gatling", C(0xFFD84A), C(0xFFF2B0), 0.55f), 32f, 0f, a.GatlingHit, DamagePopupStyle.None, 30, 60);
            a.BloomShot = Projectile("BloomSeed", ProjectileVariant(blaster, "BloomSeed", C(0x5CFF7A), C(0x5CFFE6), 1.1f), 13f, 0f, a.Bloom, DamagePopupStyle.None, 8, 16);
            a.Cryo = Projectile("CryoShard", AssetDatabase.LoadAssetAtPath<GameObject>(ice), 15f, 0f, a.IceHit, DamagePopupStyle.None, 8, 16);
            a.Pumpkin = Projectile("SoulPumpkin", ProjectileVariant(mortar, "SoulPumpkin", C(0xFF8A2A), C(0xB85CFF), 1.5f), 9f, 2.5f, a.Soul, DamagePopupStyle.Kinetic, 6, 12);
            a.Quantum = Projectile("QuantumWarhead", ProjectileVariant(rocket, "QuantumWarhead", C(0xBFE0FF), C(0x5CEBFF), 1.15f), 9f, 2.2f, a.QuantumBlast, DamagePopupStyle.Fire, 4, 8);
            a.Omega = Projectile("OmegaBeam", ProjectileVariant(blaster, "OmegaBeam", C(0x5CEBFF), Color.white, 1.25f), 24f, 0f, a.Electric, DamagePopupStyle.Kinetic, 8, 16);
            a.OmegaOrb = Projectile("OmegaOrb", ProjectileVariant(blaster, "OmegaOrb", C(0xFFC23C), C(0x5CEBFF), 2.3f), 18f, 0f, a.OmegaBlast, DamagePopupStyle.Kinetic, 4, 8);
        }

        // ================================================================== tower specs

        private sealed class Spec
        {
            public string Id, Name, Model, Card, Folder, Description, TypeLabel, CardItem;
            public TowerRarity Rarity;
            public TowerElement Element;
            public TargetingMode Target;
            public Vector3[] Levels; // damage, range, attacks per second (in-level Lv1-3)
            public int[] Energy;
            public int BuildCost;
            public bool Aims;
            public bool TwinMuzzles;
            public Vector3 Muzzle;
            public ProjectileDefinition Projectile;
            public VfxDefinition MuzzleVfx;
            public Action<TowerMechanics> Mechanics;
        }

        private static Vector3[] Levels(float damage, float range, float aps)
        {
            // In-level upgrades follow the classic towers' shape (damage x1.6 / x2.5), with a gentler speed gain.
            return new[]
            {
                new Vector3(damage, range, aps),
                new Vector3(R(damage * 1.6f), range + 0.4f, aps * 1.06f),
                new Vector3(R(damage * 2.5f), range + 0.8f, aps * 1.15f),
            };
        }

        private static int[] EnergyFor(TowerRarity rarity)
        {
            switch (rarity)
            {
                case TowerRarity.Legendary: return new[] { 17, 25, 74 };
                case TowerRarity.Epic: return new[] { 14, 20, 61 };
                default: return new[] { 12, 17, 52 };
            }
        }

        private static float CostMultiplier(TowerRarity rarity)
        {
            return rarity == TowerRarity.Legendary ? 1.65f : rarity == TowerRarity.Epic ? 1.35f : 1.15f;
        }

        private static TowerPerk Perk(int level, TowerPerkKind kind, float value, string label)
        {
            return new TowerPerk { Level = level, Kind = kind, Value = value, Label = label };
        }

        private static IEnumerable<Spec> Specs(Assets a)
        {
            // ---------------------------------------------------------------- Rare
            yield return new Spec
            {
                Id = "tower_gatling", Name = "Graveyard Gatling", Model = "PF_Tower_GraveyardGatling", Card = "Graveyard Gatling", Folder = "Event",
                Rarity = TowerRarity.Rare, Element = TowerElement.Physical, TypeLabel = "Physical", Target = TargetingMode.First, CardItem = "card_turret",
                Description = "Unleashes a relentless stream of rounds against a single target, excelling at sustained damage against bosses and elites.",
                Levels = Levels(5.2f, 7.2f, 6.667f), Aims = true, Muzzle = new Vector3(0f, 0.86f, -0.95f), Projectile = a.Gatling, MuzzleVfx = a.GatlingMuzzle,
                Mechanics = m =>
                {
                    m.Kind = TowerMechanicKind.Projectile; m.DamageType = DamageType.Physical; m.CritChance = 0.05f;
                    m.BurstShots = 20; m.BurstCooldown = 1f;
                    m.DamageGrowth = 1.08f; m.IntervalReduction = 0.05f; m.RangeBonus = new Vector3(0.03f, 0.06f, 0.10f);
                    m.Perks = new[] { Perk(5, TowerPerkKind.BurstShots, 0.2f, "Heat capacity +20% (24 shots per burst)."), Perk(10, TowerPerkKind.BurstCooldown, 0.25f, "Overheat cool-down -25%.") };
                    m.EffectColor = C(0xFFD84A); m.EffectColorSecondary = Color.white;
                    m.Signature = "Heat: 20 shots, then the barrels cool down for 1 s.";
                },
            };
            yield return new Spec
            {
                Id = "tower_bloom", Name = "Bloom Plasma", Model = "PF_Tower_BloomPlasma", Card = "Bloom Plasma", Folder = "Event",
                Rarity = TowerRarity.Rare, Element = TowerElement.Poison, TypeLabel = "Poison", Target = TargetingMode.Strongest, CardItem = "card_ice_dagger",
                Description = "Plants volatile alien spores into enemies, dealing damage over time and spreading destructive energy when targets fall.",
                Levels = Levels(17.5f, 8.2f, 0.741f), Aims = false, Muzzle = new Vector3(0f, 1.3f, 0f), Projectile = a.BloomShot,
                Mechanics = m =>
                {
                    m.Kind = TowerMechanicKind.Projectile; m.DamageType = DamageType.Energy; m.CritChance = 0.08f;
                    m.DotStatus = a.BloomSeed; m.DotSpreadStatus = a.BloomSpread; m.DotFractionPerTick = 0.5f;
                    m.DeathBurstFraction = 0.5f; m.DeathBurstRadius = 1.6f;
                    m.DamageGrowth = 1.08f; m.IntervalReduction = 0.08f; m.RangeBonus = new Vector3(0.03f, 0.06f, 0.10f);
                    m.Perks = new[] { Perk(5, TowerPerkKind.DeathBurst, 0.25f, "Seed Explosion +25%."), Perk(10, TowerPerkKind.SeedSpread, 1f, "A dying seeded enemy passes its seed on once.") };
                    m.EffectColor = C(0x5CFF7A); m.EffectColorSecondary = C(0x5CFFE6); m.SpecialVfx = a.Bloom;
                    m.Signature = "Seed: damage over 4 s; a seeded enemy that dies explodes.";
                },
            };
            yield return new Spec
            {
                Id = "tower_cryo", Name = "Cryo Obelisk", Model = "PF_Tower_CryoObelisk", Card = "Cryo Obelisk", Folder = "Event",
                Rarity = TowerRarity.Rare, Element = TowerElement.Ice, TypeLabel = "Ice", Target = TargetingMode.First, CardItem = "card_ice_dagger",
                Description = "Bombards enemies with extreme cold, slowing their advance and occasionally freezing them completely.",
                Levels = Levels(21.8f, 8.4f, 0.69f), Aims = false, Muzzle = new Vector3(0f, 1.9f, 0f), Projectile = a.Cryo,
                Mechanics = m =>
                {
                    m.Kind = TowerMechanicKind.Projectile; m.DamageType = DamageType.Energy; m.CritChance = 0.10f;
                    m.HitStatus = a.CryoChill; m.FreezeStatus = a.CryoFreeze; m.MasteryFreezeStatus = a.CryoFreezeMastery; m.FreezeChance = 0.18f;
                    m.DamageGrowth = 1.08f; m.IntervalReduction = 0.08f; m.RangeBonus = new Vector3(0.03f, 0.06f, 0.10f);
                    m.Perks = new[] { Perk(5, TowerPerkKind.FreezeDuration, 0.2f, "Freeze lasts +0.2 s."), Perk(10, TowerPerkKind.FrozenVulnerability, 0.1f, "Frozen enemies take +10% damage from every tower.") };
                    m.EffectColor = C(0x9FE6FF); m.EffectColorSecondary = Color.white;
                    m.Signature = "Chill slows 28%; 18% freeze chance; 4 hits in a row always freeze.";
                },
            };

            // ---------------------------------------------------------------- Epic
            yield return new Spec
            {
                Id = "tower_pumpkin", Name = "Pumpkin Soul Cannon", Model = "PF_Tower_PumpkinSoul", Card = "Pumpkin Soul Cannon", Folder = "Event",
                Rarity = TowerRarity.Epic, Element = TowerElement.Void, TypeLabel = "Soul", Target = TargetingMode.LargestCrowd, CardItem = "card_mortar",
                Description = "Launches cursed soul pumpkins into dense enemy groups, dealing area damage and briefly slowing survivors.",
                Levels = Levels(48f, 8.6f, 0.333f), Aims = true, TwinMuzzles = true, Muzzle = new Vector3(0.83f, 0.95f, -0.76f), Projectile = a.Pumpkin, MuzzleVfx = a.MuzzleMortar,
                Mechanics = m =>
                {
                    m.Kind = TowerMechanicKind.Projectile; m.DamageType = DamageType.Energy; m.CritChance = 0.08f;
                    m.SplashRadius = 2.4f; m.SplashFraction = 0f; m.AreaStatus = a.SoulSlow;
                    m.Cycle = new[] { Step(1f, 1f), Step(1f, 1f), Step(1f, 1f), Step(1.3f, 1.5f, true) };
                    m.SpecialName = "Soul Burst";
                    m.DamageGrowth = 1.08f; m.IntervalReduction = 0.08f; m.RangeBonus = new Vector3(0.03f, 0.06f, 0.10f);
                    m.Perks = new[] { Perk(5, TowerPerkKind.SpecialRadius, 0.15f, "Soul Burst radius +15%."), Perk(10, TowerPerkKind.CycleShorter, 1f, "Soul Burst every 3 shots.") };
                    m.EffectColor = C(0xFF8A2A); m.EffectColorSecondary = C(0xB85CFF); m.SpecialVfx = a.Soul;
                    m.Signature = "Every 4th shot is a Soul Burst: +30% damage, +50% radius. Hits slow 20%.";
                },
            };
            yield return new Spec
            {
                Id = "tower_storm_coil", Name = "Storm Coil", Model = "PF_Tower_StormCoil", Card = "Storm Coil", Folder = "Event",
                Rarity = TowerRarity.Epic, Element = TowerElement.Electric, TypeLabel = "Electric", Target = TargetingMode.Closest, CardItem = "card_mortar",
                Description = "Discharges chained lightning that jumps between nearby enemies, becoming increasingly effective against clustered waves.",
                Levels = Levels(20f, 8f, 0.8f), Aims = false, Muzzle = new Vector3(0f, 1.62f, 0f),
                Mechanics = m =>
                {
                    m.Kind = TowerMechanicKind.Chain; m.DamageType = DamageType.Energy; m.CritChance = 0.07f;
                    m.ChainTargets = 4; m.ChainRange = 3f; m.ChainMultipliers = new[] { 0.75f, 0.55f, 0.40f };
                    m.OverchargeChance = 0.10f; m.OverchargeBonus = 0.20f;
                    m.DamageGrowth = 1.08f; m.IntervalReduction = 0.08f; m.RangeBonus = new Vector3(0.03f, 0.06f, 0.10f);
                    m.Perks = new[] { Perk(5, TowerPerkKind.ChainTargets, 1f, "+1 chain target."), Perk(10, TowerPerkKind.FinalChainBonus, 0.5f, "The final chain jump deals +50%.") };
                    m.EffectColor = C(0x4FE6FF); m.EffectColorSecondary = Color.white; m.ImpactVfx = a.Electric; m.SpecialVfx = a.Electric;
                    m.Signature = "Chains to 4 enemies (100 / 75 / 55 / 40%). 10% Overcharge: +1 target, +20%.";
                },
            };
            yield return new Spec
            {
                Id = "tower_arc_tesla", Name = "Arc Tesla", Model = "PF_Tower_ArcTesla", Card = "Arc Tesla", Folder = "Locked",
                Rarity = TowerRarity.Epic, Element = TowerElement.Electric, TypeLabel = "Electric", Target = TargetingMode.BossFocus, CardItem = "card_turret",
                Description = "Stores electrical energy before releasing devastating high-voltage strikes against priority targets.",
                Levels = Levels(46f, 9.5f, 0.4545f), Aims = false, Muzzle = new Vector3(0f, 1.78f, 0f),
                Mechanics = m =>
                {
                    m.Kind = TowerMechanicKind.Chain; m.DamageType = DamageType.Energy; m.CritChance = 0.12f;
                    m.ChainTargets = 2; m.ChainRange = 2.5f; m.ChainMultipliers = new[] { 0.5f };
                    m.Cycle = new[] { Step(1f, 0f), Step(1f, 0f), Step(1f, 0f), Step(1f, 0f), Step(2f, 0f, true, a.TeslaShock) };
                    m.SpecialName = "Supercharge";
                    m.DamageGrowth = 1.08f; m.IntervalReduction = 0.08f; m.RangeBonus = new Vector3(0.03f, 0.06f, 0.10f);
                    m.Perks = new[] { Perk(5, TowerPerkKind.CycleShorter, 1f, "Supercharge every 4 attacks."), Perk(10, TowerPerkKind.SpecialChains, 1f, "Supercharged strikes arc to one more enemy.") };
                    m.EffectColor = C(0x7FFFFF); m.EffectColorSecondary = Color.white; m.ImpactVfx = a.Electric; m.SpecialVfx = a.Electric;
                    m.Signature = "Arcs 50% to a second enemy. Every 5th attack: Supercharge x2 damage + 0.35 s stun.";
                },
            };
            yield return new Spec
            {
                Id = "tower_plasma_reactor", Name = "Plasma Reactor", Model = "PF_Tower_PlasmaReactor", Card = "Plasma Reactor", Folder = "Locked",
                Rarity = TowerRarity.Epic, Element = TowerElement.Plasma, TypeLabel = "Plasma", Target = TargetingMode.Closest, CardItem = "card_mortar",
                Description = "Radiates unstable plasma energy around itself, continuously damaging every enemy that enters its field.",
                Levels = new[] { new Vector3(6f, 4.5f, 2f), new Vector3(9.6f, 4.8f, 2f), new Vector3(15f, 5.1f, 2f) },
                Aims = false, Muzzle = new Vector3(0f, 0.82f, 0f),
                Mechanics = m =>
                {
                    m.Kind = TowerMechanicKind.Aura; m.DamageType = DamageType.Energy; m.CritChance = 0.04f;
                    m.PulseEnergy = 12f; m.PulseCooldown = 7f; m.PulseDamageMultiplier = 4f; m.PulseStatus = a.PlasmaSlow; m.MaxTargets = 8;
                    m.DamageGrowth = 1.08f; m.IntervalReduction = 0f; m.RangeBonus = new Vector3(0.03f, 0.06f, 0.10f);
                    m.Perks = new[] { Perk(5, TowerPerkKind.PulseCooldown, 1f, "Plasma Pulse cool-down -1 s."), Perk(10, TowerPerkKind.PulseSlow, 1f, "Plasma Pulse slows 15% for 1 s.") };
                    m.EffectColor = C(0x4FE6FF); m.EffectColorSecondary = C(0xB85CFF); m.SpecialVfx = a.Plasma;
                    m.Signature = "Burns everything around it twice a second; 12 burns charge a Plasma Pulse (x4).";
                },
            };

            // ---------------------------------------------------------------- Legendary
            yield return new Spec
            {
                Id = "tower_singularity", Name = "Singularity", Model = "PF_Tower_Singularity", Card = "Singularity", Folder = "Event",
                Rarity = TowerRarity.Legendary, Element = TowerElement.Void, TypeLabel = "Gravity", Target = TargetingMode.LargestCrowd, CardItem = "card_ice_dagger",
                Description = "Creates miniature gravitational anomalies that damage and slow entire groups trapped within their influence.",
                Levels = Levels(10.5f, 9f, 0.2222f), Aims = false, Muzzle = new Vector3(0f, 1.45f, 0f),
                Mechanics = m =>
                {
                    m.Kind = TowerMechanicKind.Field; m.DamageType = DamageType.Energy; m.CritChance = 0.04f;
                    m.FieldRadius = 3f; m.FieldDuration = 3f; m.FieldTick = 0.5f; m.FieldStatus = a.GravitySlow;
                    m.FieldExtendPerKill = 0.2f; m.FieldMaxExtend = 1f; m.MaxTargets = 6;
                    m.DamageGrowth = 1.08f; m.IntervalReduction = 0.08f; m.RangeBonus = new Vector3(0.03f, 0.06f, 0.10f);
                    m.Perks = new[] { Perk(5, TowerPerkKind.FieldRadius, 0.1f, "Singularity radius +10%."), Perk(10, TowerPerkKind.FieldExtension, 1f, "Kills inside extend it twice as much.") };
                    m.EffectColor = C(0xFF3FBF); m.EffectColorSecondary = C(0x8A4DFF); m.SpecialVfx = a.Gravity;
                    m.Signature = "A 3 s black hole: damage every 0.5 s and 35% slow (bosses resist half). Kills inside extend it.";
                },
            };
            yield return new Spec
            {
                Id = "tower_quantum_missile", Name = "Quantum Missile", Model = "PF_Tower_QuantumMissile", Card = "Quantum Missile", Folder = "Ultimate",
                Rarity = TowerRarity.Legendary, Element = TowerElement.Fire, TypeLabel = "Explosive", Target = TargetingMode.BossFocus, CardItem = "card_turret",
                Description = "Launches long-range quantum warheads designed to annihilate bosses and heavily armored targets.",
                Levels = Levels(120f, 11f, 0.2222f), Aims = true, Muzzle = new Vector3(0f, 0.8f, -0.6f), Projectile = a.Quantum, MuzzleVfx = a.MuzzleMortar,
                Mechanics = m =>
                {
                    m.Kind = TowerMechanicKind.Projectile; m.DamageType = DamageType.Explosive; m.CritChance = 0.15f;
                    m.SplashRadius = 1.6f; m.SplashFraction = 0.35f; m.BossBonus = 0.2f;
                    m.DamageGrowth = 1.08f; m.IntervalReduction = 0.08f; m.RangeBonus = new Vector3(0.03f, 0.06f, 0.10f);
                    m.Perks = new[] { Perk(5, TowerPerkKind.BossBonus, 0.1f, "Boss damage +10%."), Perk(10, TowerPerkKind.SecondaryExplosion, 0.5f, "Each warhead triggers a second, wider explosion.") };
                    m.EffectColor = C(0xBFE0FF); m.EffectColorSecondary = Color.white; m.SpecialVfx = a.QuantumBlast;
                    m.Signature = "+20% damage to bosses; 35% splash around the target.";
                },
            };
            yield return new Spec
            {
                Id = "tower_omega", Name = "Omega Annihilator", Model = "PF_Tower_OmegaAnnihilator", Card = "Omega Annihilator", Folder = "Ultimate",
                Rarity = TowerRarity.Legendary, Element = TowerElement.Electric, TypeLabel = "Energy", Target = TargetingMode.Smart, CardItem = "card_turret",
                Description = "An adaptive endgame weapon platform that alternates between precision fire, energy bursts and devastating Omega blasts.",
                Levels = Levels(49f, 10f, 0.556f), Aims = true, Muzzle = new Vector3(0f, 1.42f, -1.05f), Projectile = a.Omega, MuzzleVfx = a.OmegaMuzzle,
                Mechanics = m =>
                {
                    m.Kind = TowerMechanicKind.Projectile; m.DamageType = DamageType.Energy; m.CritChance = 0.12f;
                    m.SplashRadius = 2f; m.SplashFraction = 0.5f; // the target takes it all, the area 50%: versatile, never the best AOE
                    m.Cycle = new[] { Step(0.8f, 0f), Step(1f, 0.7f), Step(1.6f, 1f, true, null, a.OmegaOrb) };
                    m.SpecialName = "Omega Blast";
                    m.DamageGrowth = 1.08f; m.IntervalReduction = 0.08f; m.RangeBonus = new Vector3(0.03f, 0.06f, 0.10f);
                    m.UpgradeCostMultiplier = 1.8f;
                    m.Perks = new[] { Perk(5, TowerPerkKind.SpecialRadius, 0.2f, "Omega Blast radius +20%."), Perk(10, TowerPerkKind.EmpoweredSpecial, 0.25f, "Every third Omega Blast deals +25%.") };
                    m.EffectColor = C(0xFFC23C); m.EffectColorSecondary = C(0x5CEBFF); m.SpecialVfx = a.OmegaBlast;
                    m.Signature = "3-shot cycle: Precision Beam (x0.8), Energy Burst (small area), Omega Blast (x1.6); areas deal 50% around the target.";
                },
            };
        }

        private static TowerShotStep Step(float damage, float radius, bool special = false, StatusEffectDefinition status = null, ProjectileDefinition projectile = null)
        {
            return new TowerShotStep { DamageMultiplier = damage, RadiusMultiplier = radius, Special = special, Status = status, Projectile = projectile };
        }

        // ================================================================== tower build

        private static TowerDefinition BuildTower(Spec spec, Material line)
        {
            GameObject model = FindShowcase(spec.Model);
            string prefabPath = $"{TowerPrefabFolder}/Tower_{spec.Model.Replace("PF_Tower_", "")}.prefab";
            GameObject prefab = BuildGameplayPrefab(spec, model, prefabPath, line);

            string defPath = $"{DataFolder}/TowerDefinition_{spec.Model.Replace("PF_Tower_", "")}.asset";
            var definition = AssetDatabase.LoadAssetAtPath<TowerDefinition>(defPath);
            if (definition == null)
            {
                definition = ScriptableObject.CreateInstance<TowerDefinition>();
                AssetDatabase.CreateAsset(definition, defPath);
            }

            Sprite thumb = AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/_Game/Art/Sprite/MainMenu/Defense/Towers/Thumb_Tower_{spec.Model.Replace("PF_Tower_", "")}.png");
            var look = AssetDatabase.LoadAssetAtPath<AlienDefense.UI.Defense.TowerCardVisualConfig>("Assets/_Game/Data/UI/TowerCardVisualConfig.asset");
            Sprite typeIcon = look != null ? look.GetElement(spec.Element).Icon : null;

            // The mechanic block is a plain [Serializable] class: build it in C# and hand it over first, so the
            // SerializedObject below (and the definition's OnValidate) already sees it.
            var mechanics = new TowerMechanics();
            spec.Mechanics(mechanics);
            if (mechanics.UpgradeCostMultiplier <= 0f)
            {
                mechanics.UpgradeCostMultiplier = CostMultiplier(spec.Rarity);
            }

            typeof(TowerDefinition).GetField("_mechanics", (System.Reflection.BindingFlags)36).SetValue(definition, mechanics);

            var so = new SerializedObject(definition);
            so.FindProperty("_id").stringValue = spec.Id;
            so.FindProperty("_displayName").stringValue = spec.Name;
            so.FindProperty("_icon").objectReferenceValue = thumb;
            so.FindProperty("_statsIcon").objectReferenceValue = thumb;
            so.FindProperty("_statsTypeIcon").objectReferenceValue = typeIcon;
            so.FindProperty("_choiceCardSprite").objectReferenceValue = null;
            so.FindProperty("_description").stringValue = spec.Description;
            // Only a fresh tower borrows its archetype's card; once AlienDefense/Setup/41 has given it its own upgrade
            // card that link is kept (re-running this menu must never send a tower back to a shared card).
            SerializedProperty cardItem = so.FindProperty("_upgradeCardItemId");
            if (string.IsNullOrEmpty(cardItem.stringValue))
            {
                cardItem.stringValue = spec.CardItem;
            }
            so.FindProperty("_damageTypeLabel").stringValue = spec.TypeLabel;
            so.FindProperty("_prefab").objectReferenceValue = prefab.GetComponent<TowerController>();
            so.FindProperty("_buildCost").intValue = spec.Rarity == TowerRarity.Legendary ? 220 : spec.Rarity == TowerRarity.Epic ? 170 : 140;
            so.FindProperty("_sellPercentage").floatValue = 0.5f;
            so.FindProperty("_unlockCost").intValue = 200;
            so.FindProperty("_defaultTargetingMode").intValue = (int)spec.Target;
            so.FindProperty("_projectileDefinition").objectReferenceValue = spec.Projectile;
            so.FindProperty("_attackBehavior").intValue = (int)TowerAttackBehavior.Standard;
            so.FindProperty("_statusEffectOnHit").objectReferenceValue = null;
            so.FindProperty("_splashRadius").floatValue = 0f;
            so.FindProperty("_rarity").intValue = (int)spec.Rarity;
            so.FindProperty("_element").intValue = (int)spec.Element;
            so.FindProperty("_previewPrefab").objectReferenceValue = model;
            so.FindProperty("_muzzleVfxDefinition").objectReferenceValue = spec.MuzzleVfx;

            int[] energy = spec.Energy ?? EnergyFor(spec.Rarity);
            if (spec.Id == "tower_omega")
            {
                energy = new[] { 18, 27, 80 };
            }

            SerializedProperty levels = so.FindProperty("_levels");
            levels.arraySize = spec.Levels.Length;
            for (int i = 0; i < spec.Levels.Length; i++)
            {
                SerializedProperty level = levels.GetArrayElementAtIndex(i);
                level.FindPropertyRelative("_upgradeCost").intValue = i == 0 ? 0 : Mathf.RoundToInt((i == 1 ? 120 : 220) * CostMultiplier(spec.Rarity));
                level.FindPropertyRelative("_energyCost").intValue = energy[Mathf.Min(i, energy.Length - 1)];
                level.FindPropertyRelative("_damage").floatValue = spec.Levels[i].x;
                level.FindPropertyRelative("_range").floatValue = spec.Levels[i].y;
                level.FindPropertyRelative("_attacksPerSecond").floatValue = spec.Levels[i].z;
                level.FindPropertyRelative("_turretRotationSpeed").floatValue = spec.Aims ? 540f : 0f;
                level.FindPropertyRelative("_activeMuzzles").intValue = spec.TwinMuzzles ? 2 : 1;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(definition);
            Report.AppendLine($"  {spec.Name}: {AssetDatabase.GetAssetPath(definition)} / {prefabPath}");
            return definition;
        }

        private static GameObject BuildGameplayPrefab(Spec spec, GameObject model, string path, Material line)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
            {
                AssetDatabase.CopyAsset(TemplatePrefab, path);
            }

            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                // Clear whatever model / helpers a previous run (or the Blaster template) left.
                for (int i = root.transform.childCount - 1; i >= 0; i--)
                {
                    Transform child = root.transform.GetChild(i);
                    if (child.name.StartsWith("Model", StringComparison.Ordinal) || child.name.StartsWith("FirePoint", StringComparison.Ordinal))
                    {
                        Object.DestroyImmediate(child.gameObject);
                    }
                }

                var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
                instance.name = "Model_" + spec.Model.Replace("PF_Tower_", "");
                Transform m = instance.transform;
                m.localPosition = Vector3.zero;
                m.localRotation = Quaternion.identity;
                Bounds bounds = ModelBounds(model);
                float biggest = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
                float scale = Mathf.Clamp(ModelSize / Mathf.Max(0.01f, biggest), 0.45f, 0.85f);
                m.localScale = Vector3.one * scale;

                // The build hologram clones the "Model_" branch and needs it script-free: the idle motion moves to
                // the tower root (same targets inside the model), so the model branch is pure meshes.
                var modelIdle = instance.GetComponent<TowerIdleAnimator>();
                if (modelIdle != null)
                {
                    var rootIdle = root.GetComponent<TowerIdleAnimator>();
                    if (rootIdle == null)
                    {
                        rootIdle = root.AddComponent<TowerIdleAnimator>();
                    }

                    var source = new SerializedObject(modelIdle);
                    var target = new SerializedObject(rootIdle);
                    target.CopyFromSerializedProperty(source.FindProperty("_spins"));
                    target.CopyFromSerializedProperty(source.FindProperty("_bobs"));
                    target.CopyFromSerializedProperty(source.FindProperty("_pulses"));
                    target.ApplyModifiedPropertiesWithoutUndo();
                    Object.DestroyImmediate(modelIdle);
                }

                Transform rotator = Find(m, "Rotator");
                Transform parent = spec.Aims && rotator != null ? rotator : m;
                Transform fire = MakePoint("FirePoint", parent, m.TransformPoint(spec.Muzzle));
                Transform second = spec.TwinMuzzles ? MakePoint("FirePoint_L", parent, m.TransformPoint(new Vector3(-spec.Muzzle.x, spec.Muzzle.y, spec.Muzzle.z))) : null;

                var attack = root.GetComponent<TowerAttackController>();
                var attackSo = new SerializedObject(attack);
                attackSo.FindProperty("_firePoint").objectReferenceValue = fire;
                SerializedProperty extras = attackSo.FindProperty("_extraFirePoints");
                extras.arraySize = second != null ? 1 : 0;
                if (second != null)
                {
                    extras.GetArrayElementAtIndex(0).objectReferenceValue = second;
                }

                attackSo.FindProperty("_alternateFirePoints").boolValue = second != null;
                attackSo.ApplyModifiedPropertiesWithoutUndo();

                var visual = root.GetComponent<TowerVisual>();
                var visualSo = new SerializedObject(visual);
                visualSo.FindProperty("_turretPivot").objectReferenceValue = spec.Aims ? rotator : null;
                visualSo.FindProperty("_forwardAxis").vector3Value = new Vector3(0f, 0f, -1f);
                visualSo.ApplyModifiedPropertiesWithoutUndo();

                var construction = root.GetComponent<TowerConstructionVFX>();
                if (construction != null)
                {
                    var constructionSo = new SerializedObject(construction);
                    constructionSo.FindProperty("_visualRoot").objectReferenceValue = m;
                    constructionSo.ApplyModifiedPropertiesWithoutUndo();
                }

                var box = root.GetComponent<BoxCollider>();
                if (box != null)
                {
                    float height = bounds.size.y * scale;
                    float width = Mathf.Max(bounds.size.x, bounds.size.z) * scale * 0.8f;
                    box.center = new Vector3(0f, height * 0.5f, 0f);
                    box.size = new Vector3(width, height, width);
                }

                var vfx = root.GetComponent<TowerMechanicVfx>();
                if (vfx == null)
                {
                    vfx = root.AddComponent<TowerMechanicVfx>();
                }

                var vfxSo = new SerializedObject(vfx);
                vfxSo.FindProperty("_lineMaterial").objectReferenceValue = line;
                vfxSo.ApplyModifiedPropertiesWithoutUndo();

                root.name = Path.GetFileNameWithoutExtension(path);
                return PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static Transform MakePoint(string name, Transform parent, Vector3 world)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = world;
            go.transform.rotation = parent.rotation * Quaternion.Euler(0f, 180f, 0f); // muzzles face the model's front (-Z)
            return go.transform;
        }

        private static Bounds ModelBounds(GameObject model)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            try
            {
                Bounds bounds = default;
                bool any = false;
                foreach (Renderer r in instance.GetComponentsInChildren<Renderer>())
                {
                    if (!any)
                    {
                        bounds = r.bounds;
                        any = true;
                    }
                    else
                    {
                        bounds.Encapsulate(r.bounds);
                    }
                }

                return bounds;
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        private static void LinkCards(List<TowerDefinition> towers)
        {
            var config = AssetDatabase.LoadAssetAtPath<DefenseMetaConfig>(ConfigPath);
            if (config == null)
            {
                Report.AppendLine("DefenseMetaConfig missing - cards not linked.");
                return;
            }

            var so = new SerializedObject(config);
            SerializedProperty cards = so.FindProperty("_comingSoonCards");
            int linked = 0;
            for (int i = 0; i < cards.arraySize; i++)
            {
                SerializedProperty card = cards.GetArrayElementAtIndex(i);
                string name = card.FindPropertyRelative("DisplayName").stringValue;
                TowerDefinition tower = towers.Find(t => t != null && t.DisplayName == name);
                if (tower == null)
                {
                    continue;
                }

                card.FindPropertyRelative("Tower").objectReferenceValue = tower;
                card.FindPropertyRelative("Rarity").intValue = (int)tower.Rarity;
                card.FindPropertyRelative("Element").intValue = (int)tower.Element;
                if (tower.StatsTypeIcon != null)
                {
                    card.FindPropertyRelative("TypeIcon").objectReferenceValue = tower.StatsTypeIcon;
                }
                card.FindPropertyRelative("Description").stringValue = tower.Description;
                linked++;
            }

            // The TEMPORARY "Test Unlock Announced Towers" flag is left as it is (turned OFF 2026-11-27 after the final QA - a rebuild must not
            // switch every collection tower back on for all players).
            bool testUnlock = so.FindProperty("_testUnlockAnnouncedTowers").boolValue;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(config);
            Report.AppendLine($"DefenseMetaConfig: {linked} cards linked to their tower, rarity set, test unlock {(testUnlock ? "ON" : "OFF")} (unchanged).");
        }

        // ================================================================== variants

        private static VfxDefinition LoadVfx(string name)
        {
            return AssetDatabase.LoadAssetAtPath<VfxDefinition>($"Assets/_Game/Data/Vfx/{name}.asset");
        }

        /// <summary>A recoloured copy of an existing pooled effect (file-copied from the source each run so the tint
        /// never compounds; the copy keeps its GUID).</summary>
        private static VfxDefinition VfxVariant(VfxDefinition source, string name, Color primary, Color secondary, float scale)
        {
            if (source == null)
            {
                return null;
            }

            var sourceSo = new SerializedObject(source);
            string sourcePrefab = AssetDatabase.GetAssetPath(sourceSo.FindProperty("_prefab").objectReferenceValue);
            string prefabPath = $"{VfxPrefabFolder}/Vfx_{name}.prefab";
            CopyFileKeepGuid(sourcePrefab, prefabPath);
            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                Tint(root, primary, secondary);
                root.transform.localScale = root.transform.localScale * scale;
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            string defPath = $"{VfxDataFolder}/VfxDefinition_{name}.asset";
            var definition = AssetDatabase.LoadAssetAtPath<VfxDefinition>(defPath);
            if (definition == null)
            {
                AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(source), defPath);
                definition = AssetDatabase.LoadAssetAtPath<VfxDefinition>(defPath);
            }

            var so = new SerializedObject(definition);
            so.FindProperty("_id").stringValue = "vfx_" + name.ToLowerInvariant();
            so.FindProperty("_lifetime").floatValue = sourceSo.FindProperty("_lifetime").floatValue;
            so.FindProperty("_prefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath).GetComponent<PooledVfx>();
            so.ApplyModifiedPropertiesWithoutUndo();
            return definition;
        }

        /// <summary>A recoloured, rescaled copy of a projectile prefab (mesh material, trail and particles).</summary>
        private static GameObject ProjectileVariant(string sourcePath, string name, Color primary, Color secondary, float scale)
        {
            string path = $"{ProjectilePrefabFolder}/Projectile_{name}.prefab";
            CopyFileKeepGuid(sourcePath, path);
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                Tint(root, primary, secondary);
                foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    Material source = renderer.sharedMaterial;
                    if (source == null)
                    {
                        continue;
                    }

                    string matPath = $"{MaterialFolder}/MAT_Projectile_{name}_{renderer.name}.mat";
                    var material = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                    if (material == null)
                    {
                        material = new Material(source);
                        AssetDatabase.CreateAsset(material, matPath);
                    }
                    else
                    {
                        material.shader = source.shader;
                        material.CopyPropertiesFromMaterial(source);
                    }

                    Color tint = Color.Lerp(primary, Color.white, 0.15f);
                    if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", tint);
                    if (material.HasProperty("_Color")) material.SetColor("_Color", tint);
                    if (material.HasProperty("_EmissionColor"))
                    {
                        material.SetColor("_EmissionColor", primary * 1.5f);
                        material.EnableKeyword("_EMISSION");
                    }

                    EditorUtility.SetDirty(material);
                    renderer.sharedMaterial = material;
                    renderer.transform.localScale *= scale;
                }

                foreach (TrailRenderer trail in root.GetComponentsInChildren<TrailRenderer>(true))
                {
                    // A trail sharing the bolt's (blue) material takes the tinted copy too, or it stays blue.
                    Material trailSource = trail.sharedMaterial;
                    if (trailSource != null && trailSource.HasProperty("_BaseColor") && trailSource.GetTexture("_BaseMap") == null)
                    {
                        string trailPath = $"{MaterialFolder}/MAT_Projectile_{name}_Trail.mat";
                        var trailMaterial = AssetDatabase.LoadAssetAtPath<Material>(trailPath);
                        if (trailMaterial == null)
                        {
                            trailMaterial = new Material(trailSource);
                            AssetDatabase.CreateAsset(trailMaterial, trailPath);
                        }
                        else
                        {
                            trailMaterial.shader = trailSource.shader;
                            trailMaterial.CopyPropertiesFromMaterial(trailSource);
                        }

                        trailMaterial.SetColor("_BaseColor", primary); // URP Unlit ignores vertex colour: tint the material
                        EditorUtility.SetDirty(trailMaterial);
                        trail.sharedMaterial = trailMaterial;
                    }

                    trail.startColor = new Color(primary.r, primary.g, primary.b, trail.startColor.a);
                    trail.endColor = new Color(secondary.r, secondary.g, secondary.b, 0f);
                    trail.widthMultiplier *= Mathf.Sqrt(scale);
                }

                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        private static void Tint(GameObject root, Color primary, Color secondary)
        {
            foreach (ParticleSystem system in root.GetComponentsInChildren<ParticleSystem>(true))
            {
                ParticleSystem.MainModule main = system.main;
                ParticleSystem.MinMaxGradient color = main.startColor;
                switch (color.mode)
                {
                    case ParticleSystemGradientMode.Color:
                    {
                        Color c = color.color;
                        if (Luminance(c) < 0.3f)
                        {
                            continue; // smoke stays smoke
                        }

                        bool white = c.r > 0.9f && c.g > 0.9f && c.b > 0.9f;
                        Color tinted = white ? Color.Lerp(primary, Color.white, 0.3f) : primary;
                        main.startColor = new Color(tinted.r, tinted.g, tinted.b, c.a);
                        break;
                    }

                    case ParticleSystemGradientMode.TwoColors:
                    {
                        if (Luminance(color.colorMax) < 0.3f)
                        {
                            continue;
                        }

                        main.startColor = new ParticleSystem.MinMaxGradient(
                            new Color(primary.r, primary.g, primary.b, color.colorMin.a),
                            new Color(secondary.r, secondary.g, secondary.b, color.colorMax.a));
                        break;
                    }

                    default:
                        main.startColor = new ParticleSystem.MinMaxGradient(primary, secondary);
                        break;
                }

                // The cartoon effects get their orange from colour-over-lifetime: swap its colours, keep its fade.
                ParticleSystem.ColorOverLifetimeModule overLife = system.colorOverLifetime;
                if (overLife.enabled && overLife.color.mode == ParticleSystemGradientMode.Gradient && overLife.color.gradient != null)
                {
                    Gradient source = overLife.color.gradient;
                    var gradient = new Gradient();
                    gradient.SetKeys(
                        new[] { new GradientColorKey(Color.Lerp(primary, Color.white, 0.25f), 0f), new GradientColorKey(primary, 0.45f), new GradientColorKey(secondary, 1f) },
                        source.alphaKeys);
                    overLife.color = new ParticleSystem.MinMaxGradient(gradient);
                }
            }
        }

        private static float Luminance(Color c)
        {
            return c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
        }

        private static ProjectileDefinition Projectile(string name, GameObject prefab, float speed, float arc, VfxDefinition hit,
            DamagePopupStyle popup, int prewarm, int capacity)
        {
            string path = $"{ProjectileDataFolder}/Projectile_{name}.asset";
            var definition = AssetDatabase.LoadAssetAtPath<ProjectileDefinition>(path);
            if (definition == null)
            {
                definition = ScriptableObject.CreateInstance<ProjectileDefinition>();
                AssetDatabase.CreateAsset(definition, path);
            }

            var so = new SerializedObject(definition);
            so.FindProperty("_id").stringValue = "projectile_" + name.ToLowerInvariant();
            so.FindProperty("_displayName").stringValue = name;
            so.FindProperty("_prefab").objectReferenceValue = prefab != null ? prefab.GetComponent<ProjectileController>() : null;
            so.FindProperty("_speed").floatValue = speed;
            so.FindProperty("_maximumLifetime").floatValue = 5f;
            so.FindProperty("_hitDistance").floatValue = 0.3f;
            so.FindProperty("_arcHeight").floatValue = arc;
            so.FindProperty("_hitVfxDefinition").objectReferenceValue = hit;
            so.FindProperty("_damagePopupStyle").intValue = (int)popup;
            so.FindProperty("_poolPrewarmCount").intValue = prewarm;
            so.FindProperty("_poolDefaultCapacity").intValue = capacity;
            so.FindProperty("_poolMaximumSize").intValue = Mathf.Max(capacity, 120);
            so.ApplyModifiedPropertiesWithoutUndo();
            return definition;
        }

        private static StatusEffectDefinition Status(string name, string display, StatusEffectType type, float duration, float magnitude, Color tint,
            GameObject visual = null, float immunity = 0f, float damageTaken = 1f, StatusEffectDefinition proc = null, int procHits = 3,
            float procCooldown = 0.3f, float tick = 1f)
        {
            string path = $"{StatusFolder}/{name}.asset";
            var definition = AssetDatabase.LoadAssetAtPath<StatusEffectDefinition>(path);
            if (definition == null)
            {
                definition = ScriptableObject.CreateInstance<StatusEffectDefinition>();
                AssetDatabase.CreateAsset(definition, path);
            }

            var so = new SerializedObject(definition);
            so.FindProperty("_id").stringValue = "status_" + name.Replace("SE_", "").ToLowerInvariant();
            so.FindProperty("_displayName").stringValue = display;
            so.FindProperty("_type").intValue = (int)type;
            so.FindProperty("_duration").floatValue = duration;
            so.FindProperty("_magnitude").floatValue = magnitude;
            so.FindProperty("_tickInterval").floatValue = tick;
            so.FindProperty("_stackingRule").intValue = (int)StatusStackingRule.RefreshDurationOnly;
            so.FindProperty("_maxStacks").intValue = 1;
            so.FindProperty("_tintColor").colorValue = tint;
            so.FindProperty("_attachedVfxPrefab").objectReferenceValue = visual;
            so.FindProperty("_procEffect").objectReferenceValue = proc;
            so.FindProperty("_procMinHits").intValue = procHits;
            so.FindProperty("_procMaxHits").intValue = procHits;
            so.FindProperty("_procCooldown").floatValue = procCooldown;
            so.FindProperty("_reapplyImmunity").floatValue = immunity;
            so.FindProperty("_damageTakenMultiplier").floatValue = damageTaken;
            so.ApplyModifiedPropertiesWithoutUndo();
            return definition;
        }

        private static Material EnsureLineMaterial()
        {
            string path = $"{MaterialFolder}/MAT_TowerLine_Additive.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = shader;
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 2f); // additive
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            material.SetFloat("_ZWrite", 0f);
            material.SetColor("_BaseColor", Color.white);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            material.SetOverrideTag("RenderType", "Transparent");
            EditorUtility.SetDirty(material);
            return material;
        }

        // ================================================================== helpers

        private static GameObject FindShowcase(string name)
        {
            foreach (string guid in AssetDatabase.FindAssets(name + " t:Prefab", new[] { "Assets/_Game/Models/Towers" }))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                if (prefab != null && prefab.name == name)
                {
                    return prefab;
                }
            }

            throw new InvalidOperationException("Showcase model not found: " + name + " (run 37. Build Showcase Towers).");
        }

        private static Transform Find(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name)
                {
                    return t;
                }
            }

            return null;
        }

        private static void CopyFileKeepGuid(string source, string destination)
        {
            bool exists = AssetDatabase.LoadAssetAtPath<Object>(destination) != null;
            if (!exists)
            {
                AssetDatabase.CopyAsset(source, destination);
                return;
            }

            File.Copy(source, destination, true); // same content, the destination's .meta (GUID) is untouched
            AssetDatabase.ImportAsset(destination, ImportAssetOptions.ForceUpdate);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        private static float R(float value)
        {
            return Mathf.Round(value * 10f) / 10f;
        }

        private static Color C(int rgb)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
        }
    }
}
