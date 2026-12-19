using System;
using UnityEngine;

namespace AlienDefense.Meta
{
    /// <summary>Root asset for the meta-progression content added on top of the original game (battle loot,
    /// research; evolutions, crew, missions... are added here as their phases land). Assigned once on the Bootstrap
    /// scene and exposed as ApplicationServices.MetaContent, so no scene has to reference each table by hand.
    /// Every field is optional: a missing table just switches that feature off.</summary>
    [CreateAssetMenu(fileName = "MetaContentCatalog", menuName = "AlienDefense/Meta/Meta Content Catalog")]
    public sealed class MetaContentCatalog : ScriptableObject
    {
        [SerializeField]
        private Loot.BattleLootTable _battleLoot;

        [SerializeField]
        private Research.ResearchCatalog _research;

        [SerializeField]
        private Evolution.UfoEvolutionCatalog _ufoEvolution;

        [SerializeField]
        [Tooltip("Highest total PercentAdd bonus per stat from every permanent source together (research, crew, " +
            "evolutions). Stats without an entry are uncapped.")]
        private Modifiers.StatCap[] _statCaps = Array.Empty<Modifiers.StatCap>();

        [SerializeField]
        [Tooltip("Galactic Missions (daily / weekly / campaign / achievements). Empty = missions off.")]
        private AlienDefense.Missions.MissionCatalog _missions;

        [SerializeField]
        [Tooltip("Galactic Leaderboard score rules. Empty = leaderboard off.")]
        private AlienDefense.Leaderboards.LeaderboardConfig _leaderboard;

        [SerializeField]
        [Tooltip("English / Vietnamese texts of the Galactic screens. Empty = English fallbacks.")]
        private AlienDefense.UI.Localization.LocalizationTable _galacticText;

        [SerializeField]
        [UnityEngine.Tooltip("Phase 4 game modes (Endless Survival, Boss Hunt, Daily Challenge...). Empty = no events in this build.")]
        private AlienDefense.LiveOps.GameModeCatalog _gameModes;

        [SerializeField]
        [Tooltip("Galactic Saucer Collection (15 UFO looks). Empty = the original UFO only, no Hangar.")]
        private AlienDefense.Meta.Saucers.SaucerCatalog _saucers;

        [SerializeField]
        [Tooltip("Galactic Mail Center (bundled mail, art, approval gates). Empty = no mailbox.")]
        private AlienDefense.Mail.MailCatalog _mail;

        [SerializeField]
        [Tooltip("Galactic Audio (music states, sound events, bus levels, tower sound profiles). Empty = silent game.")]
        private AlienDefense.Audio.AudioCatalog _audio;

        public AlienDefense.Audio.AudioCatalog Audio => _audio;
        public AlienDefense.Meta.Saucers.SaucerCatalog Saucers => _saucers;
        public AlienDefense.Mail.MailCatalog Mail => _mail;
        public AlienDefense.LiveOps.GameModeCatalog GameModes => _gameModes;
        public AlienDefense.UI.Localization.LocalizationTable GalacticText => _galacticText;
        public AlienDefense.Missions.MissionCatalog Missions => _missions;
        public AlienDefense.Leaderboards.LeaderboardConfig Leaderboard => _leaderboard;
        public Loot.BattleLootTable BattleLoot => _battleLoot;
        public Research.ResearchCatalog Research => _research;
        public Evolution.UfoEvolutionCatalog UfoEvolution => _ufoEvolution;
        public Modifiers.StatCap[] StatCaps => _statCaps ?? Array.Empty<Modifiers.StatCap>();
    }
}
