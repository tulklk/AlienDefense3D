using AlienDefense.Meta.Saucers;

namespace AlienDefense.EditorTools.Saucers
{
    /// <summary>The 45 saucer ability CONCEPTS (3 per saucer: 1 / 3 / 5 stars). Grounded in systems that exist in the
    /// game (beam radius / speed / missile / capacity / magnet skills, abduction, energy, XP props, BuildNode, tower
    /// construction / upgrade, elements, statuses, boss ranks, base health, rewards). Every number is a PROPOSAL for the
    /// owner's balance review - nothing in battle reads these (SaucerProgressionConfig.AbilitiesApproved is off).
    /// Original names and effects - nothing copied from reference games.</summary>
    public static class SaucerAbilityData
    {
        private static SaucerAbility A(string id, string name, int star, string desc, string system, string trigger, string effect, string value,
            string cooldown, string stacking, string modes = "Campaign, Events (not Arena / leaderboard runs until approved)", string dependency = "") =>
            new SaucerAbility
            {
                Id = id, DisplayName = name, StarRequired = star, Description = desc, GameplaySystem = system, Trigger = trigger, Effect = effect,
                ProposedValue = value, Cooldown = cooldown, Stacking = stacking, Modes = modes, Dependency = dependency,
            };

        /// <summary>Index = saucer number - 1; three abilities each.</summary>
        public static readonly SaucerAbility[][] All =
        {
            new[] // 01 Galactic Scout - balanced exploration
            {
                A("ab_001_energy_collector", "Energy Collector", 1, "Energy orbs are pulled in from farther away.", "Magnet skill / energy pickups", "Passive", "Magnet pickup radius up", "+10%", "-", "Adds to the Magnet skill"),
                A("ab_001_rapid_response", "Rapid Response", 3, "Building a tower gives a short flight speed boost.", "Speed / BuildService.BuildCompleted", "Tower built", "Flight speed up", "+15% for 4 s", "10 s", "Does not stack (refreshes)"),
                A("ab_001_galactic_mastery", "Galactic Mastery", 5, "Start every battle with one free UFO skill level.", "In-battle UFO skills", "Battle start", "Grant 1 skill level (player picks)", "+1 level", "Once per battle", "-", dependency: "Skill system needs a 'grant level' entry point"),
            },
            new[] // 02 Nova Defender - defensive support
            {
                A("ab_002_guardian_protocol", "Guardian Protocol", 1, "The base takes less damage from regular zombies.", "BaseHealthService", "Passive", "Damage from Normal-rank zombies down", "-5%", "-", "Multiplies with research"),
                A("ab_002_emergency_shield", "Emergency Shield", 3, "When the base first drops below 30%, it is shielded for a moment.", "Base health / BaseDamageState", "Base health < 30% (first time)", "Base ignores damage", "4 s", "Once per battle", "-", dependency: "Base damage immunity window"),
                A("ab_002_last_bastion", "Last Bastion", 5, "Towers near the base fire faster while it is critical.", "Towers / base health", "Base health < 30%", "Attack speed of towers within 12 m of the base", "+15%", "While critical", "Highest source only", dependency: "Per-tower attack-speed modifier"),
            },
            new[] // 03 Quantum Engineer - tower construction
            {
                A("ab_003_quantum_magnet", "Quantum Magnet", 1, "Energy orbs fly to the saucer faster.", "Energy pickups / Magnet", "Passive", "Pickup pull speed up", "+20%", "-", "Adds to the Magnet skill"),
                A("ab_003_rapid_assembly", "Rapid Assembly", 3, "Towers finish construction faster.", "BuildService construction", "Tower build started", "Construction time down", "-20%", "-", "Multiplies with research"),
                A("ab_003_overclock_protocol", "Overclock Protocol", 5, "Your next tower upgrade costs less energy.", "In-battle tower upgrades", "Every 60 s", "Next upgrade energy cost down", "-2 energy", "60 s", "Does not bank (one charge)"),
            },
            new[] // 04 Velocity X - mobility
            {
                A("ab_004_turbo_drive", "Turbo Drive", 1, "The saucer flies faster.", "MetaModifierService MoveSpeed", "Passive", "Flight speed up", "+5%", "-", "Through the MoveSpeed cap"),
                A("ab_004_afterburner", "Afterburner", 3, "Abducting a zombie gives a quick speed burst.", "Abduction / Speed", "Zombie abducted", "Flight speed up", "+20% for 2 s", "6 s", "Refreshes"),
                A("ab_004_supersonic_pulse", "Supersonic Pulse", 5, "Flying at full speed releases a pulse that slows nearby zombies.", "Speed / status effects (Slow)", "3 s at full speed", "Slow regular zombies in 4 m", "-25% for 1.5 s", "12 s", "Boss CC resistance applies", dependency: "UFO-side status application"),
            },
            new[] // 05 Biohazard Reactor - abduction / crowd control
            {
                A("ab_005_mutagen_field", "Mutagen Field", 1, "Zombies inside the tractor beam move slower.", "Tractor beam / Slow", "Zombie in beam", "Move speed down", "-10%", "-", "Strongest slow only"),
                A("ab_005_containment_surge", "Containment Surge", 3, "Every fifth abduction completes almost instantly.", "Abduction", "Every 5th abduction", "Capture time down", "-60%", "-", "-"),
                A("ab_005_bio_reactor_overload", "Bio-Reactor Overload", 5, "Twenty abductions release a toxic pulse around the saucer.", "Abduction / Poison element", "20 abductions", "Poison damage in 4 m", "60 damage", "Charge-based", "-", dependency: "UFO-side area damage"),
            },
            new[] // 06 Inferno Phoenix - thermal offense
            {
                A("ab_006_ember_missile", "Ember Missile", 1, "Missile skill shots set targets on fire.", "Missile skill / Burn status", "Missile hit", "Apply Burn", "2 s", "-", "Burn refreshes"),
                A("ab_006_thermal_surge", "Thermal Surge", 3, "Upgrading a Fire tower boosts all Fire towers for a moment.", "Tower upgrade / Fire element", "Fire tower upgraded", "Fire tower damage up", "+15% for 6 s", "10 s", "Refreshes"),
                A("ab_006_phoenix_ascension", "Phoenix Ascension", 5, "When the base is nearly destroyed, missiles fire twice as fast.", "Missile skill / base health", "Base health < 15% (once)", "Missile fire rate x2", "10 s", "Once per battle", "-"),
            },
            new[] // 07 Tesla Overdrive - electric synergy
            {
                A("ab_007_static_charge", "Static Charge", 1, "Every tenth Electric tower hit arcs to one more zombie.", "Electric element / chain lightning", "10th Electric hit", "Extra chain target", "+1 target", "-", "-", dependency: "Chain hook on classic Electric towers"),
                A("ab_007_chain_amplifier", "Chain Amplifier", 3, "Chain lightning loses less power per jump.", "Chain-lightning towers (Arc Tesla, Storm Coil)", "Passive", "Chain damage falloff down", "-10%", "-", "-"),
                A("ab_007_thunder_core", "Thunder Core", 5, "Collecting energy charges a lightning strike on the toughest zombie.", "Energy pickups / Electric", "30 energy collected", "Strike the highest-health zombie in 10 m", "150 damage", "Charge-based", "Boss damage rules apply", dependency: "UFO-side strike"),
            },
            new[] // 08 Cryo Titan - frost support
            {
                A("ab_008_frost_field", "Frost Field", 1, "Ice tower slows last a little longer.", "Ice element / Slow", "Passive", "Slow duration up", "+0.5 s", "-", "-"),
                A("ab_008_absolute_zero", "Absolute Zero", 3, "Frozen zombies take more damage from every tower.", "Freeze status", "Zombie frozen", "Damage taken up", "+10%", "-", "Highest source only"),
                A("ab_008_frozen_dominion", "Frozen Dominion", 5, "Once per wave, the beam freezes nearby regular zombies.", "Tractor beam / Freeze", "Once per wave", "Freeze regular zombies in 4 m", "1.5 s", "Per wave", "Bosses immune (CC rules)", dependency: "UFO-side status application"),
            },
            new[] // 09 Phantom Eclipse - elite hunting
            {
                A("ab_009_void_hunter", "Void Hunter", 1, "Towers deal more damage to mini bosses.", "Enemy rank MiniBoss", "Passive", "Damage vs mini bosses up", "+8%", "-", "Multiplies with boss research"),
                A("ab_009_phantom_strike", "Phantom Strike", 3, "Missiles lock onto the toughest zombie in range.", "Missile skill targeting", "Missile fired", "Target highest health", "-", "-", "-"),
                A("ab_009_eclipse_protocol", "Eclipse Protocol", 5, "Critical hits on the final boss hit even harder.", "Tower crit / FinalBoss rank", "Crit on final boss", "Crit damage up", "+20%", "-", "-"),
            },
            new[] // 10 Pharaoh Ascendant - resource collection
            {
                A("ab_010_golden_harvest", "Golden Harvest", 1, "Absorbed props sometimes give extra XP.", "Prop absorption XP", "Prop absorbed", "Chance of +1 XP", "10%", "-", "-"),
                A("ab_010_ancient_fortune", "Ancient Fortune", 3, "Victories pay a few more coins.", "Victory rewards (economy)", "Victory", "Coin reward up", "+5%", "-", "Through the coin bonus cap", "Campaign only (economy approval)"),
                A("ab_010_pharaohs_blessing", "Pharaoh's Blessing", 5, "Battle loot has a small chance to be doubled.", "BattleLootTable", "Loot rolled", "Chance to double a drop", "5%", "-", "-", "Campaign only (economy approval)"),
            },
            new[] // 11 Hellstorm Reaper - heavy firepower
            {
                A("ab_011_hellfire_missile", "Hellfire Missile", 1, "Missile skill shots explode on impact.", "Missile skill", "Missile hit", "Splash damage in 1.5 m", "40% of hit", "-", "-"),
                A("ab_011_infernal_reactor", "Infernal Reactor", 3, "Each Missile skill level also shortens its reload.", "Missile skill", "Passive", "Missile cooldown down per level", "-5% per level", "-", "-"),
                A("ab_011_apocalypse_engine", "Apocalypse Engine", 5, "A heavy strike hits the largest zombie group every minute.", "Fire element / area damage", "Every 60 s", "Strike the densest group (4 m)", "200 damage", "60 s", "Boss damage rules apply", dependency: "UFO-side strike"),
            },
            new[] // 12 Solar Blossom - energy synergy
            {
                A("ab_012_solar_harvest", "Solar Harvest", 1, "The saucer carries a little more energy.", "Capacity skill", "Passive", "Energy capacity up", "+1", "-", "Adds to the Capacity skill"),
                A("ab_012_radiant_core", "Radiant Core", 3, "Levelling up in battle refunds some energy.", "In-battle XP levels / energy", "UFO level up", "Gain energy", "+2", "-", "-"),
                A("ab_012_supernova_bloom", "Supernova Bloom", 5, "A full energy hold slowly repairs the base.", "Energy capacity / base health", "Energy full for 5 s", "Heal the base", "1% max HP", "30 s", "-", dependency: "Base healing (no heal API today)"),
            },
            new[] // 13 Crimson Predator - momentum
            {
                A("ab_013_slipstream", "Slipstream", 1, "Flight speed builds up while the saucer keeps moving.", "Speed", "Moving", "Flight speed up over 3 s", "up to +8%", "-", "Resets when stopping"),
                A("ab_013_predator_instinct", "Predator Instinct", 3, "Back-to-back abductions widen the beam for a moment.", "Abduction / Radius", "2 abductions within 3 s", "Beam radius up", "+15% for 3 s", "8 s", "Refreshes"),
                A("ab_013_redline_overdrive", "Redline Overdrive", 5, "Long flights charge a double Missile volley.", "Speed / Missile skill", "200 m flown", "Next Missile volley doubled", "x2 missiles", "Charge-based", "-"),
            },
            new[] // 14 Pumpkin Phantom - seasonal supernatural
            {
                A("ab_014_lantern_glow", "Lantern Glow", 1, "Absorbing props sometimes drops an extra energy orb.", "Prop absorption / energy pickups", "Prop absorbed", "Chance to drop 1 energy", "5%", "-", "-", "Campaign, Events", "Energy economy approval (drop value is fixed today)"),
                A("ab_014_haunted_embers", "Haunted Embers", 3, "Fire towers leave a short burn on their targets.", "Fire element / Burn", "Fire tower hit", "Apply Burn", "1.5 s", "-", "Burn refreshes"),
                A("ab_014_phantom_lantern", "Phantom Lantern", 5, "Once per wave, a spectral lantern fires homing bolts.", "Area damage", "Once per wave", "Homing bolts at up to 5 zombies", "60 damage each", "Per wave", "-", dependency: "UFO-side homing projectiles"),
            },
            new[] // 15 Genesis Celestial - celestial technology
            {
                A("ab_015_celestial_harmony", "Celestial Harmony", 1, "All in-battle XP is slightly increased.", "In-battle XP", "Passive", "XP gain up", "+10%", "-", "-"),
                A("ab_015_astral_wings", "Astral Wings", 3, "Beam radius and flight speed are slightly increased.", "Radius / Speed", "Passive", "Beam radius and speed up", "+5% each", "-", "Through the stat caps"),
                A("ab_015_genesis_nova", "Genesis Nova", 5, "Once per battle, a celestial burst clears nearby regular zombies and refills energy.", "Area effect / energy", "Manual or base < 30% (once)", "Defeat regular zombies in 5 m, fill energy", "-", "Once per battle", "Bosses unaffected", dependency: "UFO-side area effect + approval (strong)"),
            },
        };
    }
}
