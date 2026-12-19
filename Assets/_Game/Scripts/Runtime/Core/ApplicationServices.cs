using AlienDefense.Economy;
using AlienDefense.Meta;
using AlienDefense.Progression;
using AlienDefense.Save;
using AlienDefense.Settings;
using AlienDefense.Towers;

namespace AlienDefense.Core
{
    /// <summary>Explicit bundle of the application-scope services a scene may need. Passed by reference
    /// from ApplicationCompositionRoot to each scene's entry point.</summary>
    public sealed class ApplicationServices
    {
        public SceneTransitionService SceneTransition { get; }
        public LevelLaunchContext LevelLaunchContext { get; }
        public LevelCatalog LevelCatalog { get; }
        public PlayerProfileService PlayerProfileService { get; }
        public SettingsService SettingsService { get; }
        public TowerCatalog TowerCatalog { get; }

        /// <summary>Rewards a finished level already granted, waiting for MainMenu to animate them into the HUD.
        /// Never null, so callers do not have to guard it.</summary>
        public PendingRewardPresentation PendingRewards { get; }

        /// <summary>Which objective chests the level just won newly achieved, waiting for MainMenu to play their
        /// reveal once. Never null.</summary>
        public PendingObjectiveReveal PendingObjectiveReveal { get; }

        /// <summary>Lobby energy spent to start a level. Null only when a caller built services without it (tests).</summary>
        public PlayEnergyService PlayEnergy { get; }

        /// <summary>Player level from saved lifetime XP. Never null (defaults when not supplied).</summary>
        public PlayerLevelCurve PlayerLevels { get; }

        /// <summary>Materials, equipment and artifacts, joined to their catalog definitions. Null when built
        /// without a MetaItemCatalog (tests, and any scene that has no inventory UI).</summary>
        public InventoryService Inventory { get; }

        /// <summary>Base building state, construction and production. Null when built without a
        /// BaseBuildingCatalog (tests, and any scene that has no base UI).</summary>
        public AlienDefense.Base.BaseProgressionService BaseProgression { get; }

        /// <summary>Meta-progression content (battle loot, later research / evolutions / missions). Null when the
        /// Bootstrap scene does not assign one - every meta feature then simply stays off.</summary>
        public MetaContentCatalog MetaContent { get; }

        /// <summary>All permanent stat bonuses (research now; crew / evolutions later) combined per stat. Always
        /// present (no sources = every multiplier is 1).</summary>
        public AlienDefense.Meta.Modifiers.MetaModifierService MetaModifiers { get; }

        /// <summary>Research Center. Null without a ResearchCatalog in MetaContent.</summary>
        public AlienDefense.Meta.Research.ResearchService Research { get; }

        /// <summary>UFO evolution path. Null without a UfoEvolutionCatalog in MetaContent.</summary>
        public AlienDefense.Meta.Evolution.UfoEvolutionService UfoEvolution { get; }

        /// <summary>Galactic Saucer Collection: ownership + the equipped saucer look (visual only). Null without a catalog.</summary>
        public AlienDefense.Meta.Saucers.SaucerService Saucers { get; }

        /// <summary>Galactic Missions. Null without a MissionCatalog in MetaContent (missions UI then stays hidden).</summary>
        public AlienDefense.Missions.MissionService Missions { get; }

        /// <summary>Galactic Leaderboard (personal records offline; online adapter not configured in this build). Null
        /// without a LeaderboardConfig in MetaContent.</summary>
        public AlienDefense.Leaderboards.LeaderboardService Leaderboard { get; }

        /// <summary>Item definitions for reward validation and icons. Null when built without one.</summary>
        public MetaItemCatalog MetaItems { get; }

        /// <summary>English / Vietnamese texts of the Galactic screens (falls back to English). Never null.</summary>
        public AlienDefense.UI.Localization.TextLocalizer Localization { get; }

        /// <summary>What MainMenu opens after loading (victory panel "Missions" button). Never null. Owned by the app
        /// root: this bundle is rebuilt on every scene load, so a fresh instance here would drop the request.</summary>
        public PendingMenuIntent MenuIntent { get; }

        /// <summary>Unity Authentication (anonymous now, account linking later). App-lifetime: owned by the app root,
        /// the same instance in every scene. Never null in a booted game; online features read the Player ID and
        /// authorization from here instead of signing in themselves.</summary>
        public AlienDefense.Online.Authentication.IPlayerAuthenticationService PlayerAuthentication { get; }

        /// <summary>The commander name every screen shows (Unity Player Names + local mirror). App-lifetime; null in
        /// tests / scenes without the app root - callers then fall back to PlayerProfileService.DisplayName.</summary>
        public AlienDefense.Online.Identity.IPlayerDisplayNameService PlayerNames { get; }

        /// <summary>Galactic Alliance (UGS Friends). App-lifetime; loaded only when the player opens it. Null without the app root.</summary>
        public AlienDefense.Online.Friends.GalacticFriendsService Friends { get; }

        /// <summary>Season reward entitlements (server-decided; claim -> apply once -> ack). Null where server seasons are
        /// not enabled for this build's environment (production today) or without the app root.</summary>
        public AlienDefense.Online.Leaderboards.SeasonRewardsService SeasonRewards { get; }

        /// <summary>GALACTIC IDENTITY 10: account-bound save + Sign Out / returning sign-in (feature-gated per environment).
        /// Null without the app root.</summary>
        public AlienDefense.Online.Accounts.AccountSessionCoordinator Accounts { get; }

        /// <summary>Global Friends, player directory and public profiles (Social Phase 1). Null where the feature is not enabled
        /// (production today) or without the app root.</summary>
        public AlienDefense.Online.Social.SocialService Social { get; }

        /// <summary>Phase 4 LiveOps (events, game modes, config, analytics, onboarding). App-lifetime hub; null without the app root.</summary>
        public AlienDefense.LiveOps.LiveOpsHub LiveOps { get; }

        /// <summary>App-wide Galactic Audio engine (music, SFX pools, loops). Same instance for every scene bundle; may be null in tests.</summary>
        public AlienDefense.Audio.GalacticAudio Audio { get; internal set; }

        /// <summary>Galactic Mail Center (inbox, claims, badges). Null without a profile or a MailCatalog.</summary>
        public AlienDefense.Mail.MailService Mail { get; }

        /// <summary>Server-authoritative Gems (Mail 4.0): built where the wallet is enabled (development), authoritative only
        /// for accounts the admin migrated. Null elsewhere: the local economy is unchanged.</summary>
        public AlienDefense.Economy.ServerWalletService Wallet { get; }

        /// <summary>Contextual onboarding over the save's one-time tips. Null without a profile.</summary>
        public AlienDefense.LiveOps.OnboardingService Onboarding { get; }

        public ApplicationServices(
            SceneTransitionService sceneTransition,
            LevelLaunchContext levelLaunchContext,
            LevelCatalog levelCatalog,
            PlayerProfileService playerProfileService,
            SettingsService settingsService,
            TowerCatalog towerCatalog = null,
            PendingRewardPresentation pendingRewards = null,
            PlayEnergyService playEnergy = null,
            PlayerLevelCurve playerLevels = null,
            MetaItemCatalog metaItemCatalog = null,
            AlienDefense.Base.BaseBuildingCatalog baseBuildingCatalog = null,
            PendingObjectiveReveal pendingObjectiveReveal = null,
            MetaContentCatalog metaContent = null,
            PendingMenuIntent menuIntent = null,
            AlienDefense.Leaderboards.PersonalBestNote personalBestNote = null,
            AlienDefense.Online.Authentication.IPlayerAuthenticationService playerAuthentication = null,
            AlienDefense.Leaderboards.ILeaderboardRemoteAdapter leaderboardRemote = null,
            AlienDefense.Online.Identity.IPlayerDisplayNameService playerNames = null,
            AlienDefense.Online.Friends.GalacticFriendsService friends = null,
            AlienDefense.Leaderboards.IFriendsProvider friendsProvider = null,
            AlienDefense.Online.Accounts.AccountSessionCoordinator accounts = null,
            AlienDefense.Online.Social.SocialService social = null,
            AlienDefense.LiveOps.LiveOpsHub liveOps = null)
        {
            LiveOps = liveOps;
            Onboarding = playerProfileService != null
                ? new AlienDefense.LiveOps.OnboardingService(playerProfileService,
                    () => liveOps == null || liveOps.Config.Current.flags == null || liveOps.Config.Current.flags.onboarding)
                : null;
            Accounts = accounts;
            Social = social;
            MetaContent = metaContent;
            PlayerAuthentication = playerAuthentication;
            PlayerNames = playerNames;
            Friends = friends;
            MenuIntent = menuIntent ?? new PendingMenuIntent();
            PendingObjectiveReveal = pendingObjectiveReveal ?? new PendingObjectiveReveal();
            SceneTransition = sceneTransition;
            LevelLaunchContext = levelLaunchContext;
            LevelCatalog = levelCatalog;
            PlayerProfileService = playerProfileService;
            SettingsService = settingsService;
            TowerCatalog = towerCatalog;
            PendingRewards = pendingRewards ?? new PendingRewardPresentation();
            PlayEnergy = playEnergy;
            PlayerLevels = playerLevels ?? new PlayerLevelCurve();
            Inventory = metaItemCatalog != null ? new InventoryService(playerProfileService, metaItemCatalog) : null;
            BaseProgression = baseBuildingCatalog != null
                ? new AlienDefense.Base.BaseProgressionService(playerProfileService, baseBuildingCatalog, metaItemCatalog)
                : null;

            MetaModifiers = new AlienDefense.Meta.Modifiers.MetaModifierService(metaContent != null ? metaContent.StatCaps : null);
            if (metaContent != null && metaContent.Research != null && playerProfileService != null)
            {
                Research = new AlienDefense.Meta.Research.ResearchService(playerProfileService, metaContent.Research, BaseProgression);
                MetaModifiers.AddSource(Research);
            }

            if (metaContent != null && metaContent.UfoEvolution != null && playerProfileService != null)
            {
                UfoEvolution = new AlienDefense.Meta.Evolution.UfoEvolutionService(playerProfileService, metaContent.UfoEvolution, PlayerLevels);
                MetaModifiers.AddSource(UfoEvolution);
            }

            if (metaContent != null && metaContent.Saucers != null && playerProfileService != null)
            {
                Saucers = new AlienDefense.Meta.Saucers.SaucerService(playerProfileService, metaContent.Saucers);
            }

            MetaItems = metaItemCatalog;
            Localization = new AlienDefense.UI.Localization.TextLocalizer(metaContent != null ? metaContent.GalacticText : null,
                () => playerProfileService != null ? playerProfileService.LanguageCode : "en");
            if (metaContent != null && metaContent.Missions != null && playerProfileService != null)
            {
                // Mission periods follow the server clock once galactic_events answered (device clock until then).
                Missions = new AlienDefense.Missions.MissionService(playerProfileService, metaContent.Missions, levelCatalog, metaItemCatalog,
                    liveOps != null ? liveOps.Clock : null);
                Missions.AttachMetaSources(Research, BaseProgression, UfoEvolution, Inventory);
                Missions.ModeObjectivesTracked = liveOps != null && liveOps.Events != null;
                if (liveOps != null && liveOps.Arena != null)
                {
                    AlienDefense.LiveOps.ArenaService arena = liveOps.Arena;
                    // Season XP for daily / weekly mission claims (client-reported source: the server counts each key once, capped per day)
                    Missions.ClaimPaid += key =>
                    {
                        if (key.StartsWith(AlienDefense.Missions.MissionService.DailyPrefix, System.StringComparison.Ordinal)) arena.ReportSeasonXp("daily_mission", key);
                        else if (key.StartsWith(AlienDefense.Missions.MissionService.WeeklyPrefix, System.StringComparison.Ordinal)) arena.ReportSeasonXp("weekly_mission", key);
                    };
                }
                AttachDerivedMissionSources(Missions, playerProfileService, PlayerLevels, towerCatalog, BaseProgression, Inventory, social);
            }

            if (metaContent != null && metaContent.Leaderboard != null && playerProfileService != null)
            {
                AlienDefense.Missions.MissionService missions = Missions;
                Leaderboard = new AlienDefense.Leaderboards.LeaderboardService(playerProfileService, metaContent.Leaderboard, levelCatalog,
                    leaderboardRemote ?? new AlienDefense.Leaderboards.NotConfiguredLeaderboardAdapter(),
                    missions != null ? (System.Func<int>)(() => CountUnlockedAchievements(missions)) : null,
                    personalBestNote,
                    playerAuthentication != null
                        ? (System.Func<string>)(() => playerAuthentication.IsAuthorized ? playerAuthentication.PlayerId : null)
                        : null,
                    friendsProvider);
            }

            if (playerProfileService != null && metaContent != null && metaContent.Mail != null)
            {
                Mail = BuildMail(playerProfileService, metaContent.Mail, metaItemCatalog, liveOps, playerAuthentication, playEnergy);
            }

            Wallet = BuildWallet(playerProfileService, playerAuthentication);
            PlayEnergy?.SetAuthority(Wallet); // Mail 7.0: server Play Energy for accounts whose wallet carries it (null = device energy)
            if (Wallet != null && Mail != null) Mail.WalletBalanceReported = Wallet.ApplyServerBalance;
            if (liveOps != null) liveOps.WalletBalanceReported = Wallet != null ? Wallet.ApplyServerBalance : (System.Action<int, int>)null; // event Gems paid into wallet_v1

            if (playerAuthentication != null && playerProfileService != null && metaContent != null && metaContent.Leaderboard != null &&
                metaContent.Leaderboard.IsSeasonEnabledFor(playerAuthentication.EnvironmentName))
            {
                SeasonRewards = new AlienDefense.Online.Leaderboards.SeasonRewardsService(playerAuthentication,
                    new AlienDefense.Online.Leaderboards.ProfileRewardGrantSink(playerProfileService));
                if (Wallet != null) SeasonRewards.WalletBalanceReported = Wallet.ApplyServerBalance; // season Gems paid into wallet_v1
            }
        }

        /// <summary>Mail sources: bundled catalog mail (+ development samples in the Editor / development builds only), LiveOps
        /// announcements, and the galactic_mail server where MailCatalog enables it for the environment (none yet).</summary>
        /// <summary>The wallet exists only in enabled environments; every call also checks that the signed-in session really runs
        /// there. The profile's Gems authority is (re)installed here for every services bundle.</summary>
        private static AlienDefense.Economy.ServerWalletService BuildWallet(PlayerProfileService profile,
            AlienDefense.Online.Authentication.IPlayerAuthenticationService auth)
        {
            if (profile == null) return null;
            string env = auth == null ? null : auth.EnvironmentName ?? AlienDefense.Online.UgsEnvironment.Selected;
            if (env == null || System.Array.IndexOf(AlienDefense.Economy.ServerWalletService.EnabledEnvironments, env) < 0)
            {
                profile.SetGemAuthority(null);
                return null;
            }

            var wallet = new AlienDefense.Economy.ServerWalletService(
                new AlienDefense.Economy.GalacticWalletBackend(new AlienDefense.LiveOps.CloudCodeModuleBackend(AlienDefense.Economy.GalacticWalletBackend.Endpoint),
                    () => auth.EnvironmentName == env && auth.IsAuthorized),
                profile, () => auth.EnvironmentName ?? env);
            wallet.BindSignIn(auth);
            profile.SetGemAuthority(wallet);
            return wallet;
        }

        private static AlienDefense.Mail.MailService BuildMail(PlayerProfileService profile, AlienDefense.Mail.MailCatalog catalog,
            MetaItemCatalog items, AlienDefense.LiveOps.LiveOpsHub liveOps, AlienDefense.Online.Authentication.IPlayerAuthenticationService auth,
            PlayEnergyService energy)
        {
            bool devSamples = UnityEngine.Application.isEditor || UnityEngine.Debug.isDebugBuild;
            var sources = new System.Collections.Generic.List<AlienDefense.Mail.IMailSource> { new AlienDefense.Mail.CatalogMailSource(catalog, devSamples) };
            if (liveOps != null && liveOps.Config != null) sources.Add(new AlienDefense.Mail.LiveOpsAnnouncementMailSource(liveOps.Config));
            // The services are built before authentication finishes, so EnvironmentName can still be null here: decide on the
            // environment the game WILL initialize (UgsEnvironment.Selected), and let every call check that the session
            // really runs there (a production session never calls the development mail backend, and vice versa).
            string mailEnvironment = auth == null ? null : auth.EnvironmentName ?? AlienDefense.Online.UgsEnvironment.Selected;
            AlienDefense.Mail.IOnlineMailBackend online = mailEnvironment != null && catalog.IsOnlineEnabledFor(mailEnvironment)
                ? new AlienDefense.Mail.GalacticMailBackend(new AlienDefense.LiveOps.CloudCodeModuleBackend(AlienDefense.Mail.GalacticMailBackend.Endpoint),
                    null, () => auth.EnvironmentName == mailEnvironment && auth.IsAuthorized)
                : null;
            return new AlienDefense.Mail.MailService(profile, catalog, items, () => System.DateTime.UtcNow, sources,
                new AlienDefense.Mail.ProfileMailRewardSink(profile, energy), new AlienDefense.Mail.MockMailRewardSink(), online);
        }

        /// <summary>Derived achievement objectives. Social ones exist only where Social is built (development today) and read the
        /// SERVER numbers (friends, gifts sent) - a local counter could be inflated by removing and re-adding friends.</summary>
        private static void AttachDerivedMissionSources(AlienDefense.Missions.MissionService missions, PlayerProfileService profile, PlayerLevelCurve levels,
            TowerCatalog towers, AlienDefense.Base.BaseProgressionService baseProgression, InventoryService inventory, AlienDefense.Online.Social.SocialService social)
        {
            missions.SetDerivedSource(AlienDefense.Missions.MissionObjective.PlayerLevelReached, () => levels.Evaluate(profile.PlayerExperience).Level);
            missions.SetDerivedSource(AlienDefense.Missions.MissionObjective.CombatPowerReached,
                () => AlienDefense.Meta.PlayerPowerCalculator.Compute(profile, towers, baseProgression, inventory));
            if (social == null) return;
            missions.GiftClaimsTracked = social.Gifts != null;
            missions.SetDerivedSource(AlienDefense.Missions.MissionObjective.FriendsMade, () =>
                social.Cosmetics.IsLoaded && social.Cosmetics.Stats.Friends >= 0 ? social.Cosmetics.Stats.Friends
                : social.Relationships.IsLoaded ? social.Relationships.Friends.Count : -1);
            missions.SetDerivedSource(AlienDefense.Missions.MissionObjective.GiftsSent, () =>
                social.Gifts.TotalSent ?? (social.Cosmetics.IsLoaded ? social.Cosmetics.Stats.GiftsSent : -1));
        }

        /// <summary>Achievement tiers completed (claimed or ready) - shown on the public profile.</summary>
        private static int CountUnlockedAchievements(AlienDefense.Missions.MissionService missions)
        {
            int count = 0;
            var list = missions.Catalog.Missions;
            for (int i = 0; i < list.Count; i++)
            {
                AlienDefense.Missions.MissionDefinition d = list[i];
                if (d == null || d.Category != AlienDefense.Missions.MissionCategory.Achievement) continue;
                AlienDefense.Missions.MissionState state = missions.GetStatus(d).State;
                if (state == AlienDefense.Missions.MissionState.Claimed || state == AlienDefense.Missions.MissionState.ReadyToClaim) count++;
            }

            return count;
        }
    }
}
