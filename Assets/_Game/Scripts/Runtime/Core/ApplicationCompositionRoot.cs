using AlienDefense.DebugTools;
using AlienDefense.Save;
using AlienDefense.Settings;
using AlienDefense.Towers;
using AlienDefense.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AlienDefense.Core
{
    /// <summary>Application-scope composition root. Exactly one instance ever exists — created on cold boot by
    /// BootstrapLoadingController and kept alive via DontDestroyOnLoad for the rest of the process, surviving
    /// every later Bootstrap reload (SceneTransitionService.TryLoadSceneViaBootstrap routes menu-to-menu
    /// transitions back through Bootstrap for its loading screen; EnsureInitialized reuses the live instance
    /// instead of creating a second one). Owns every application-scope service and pushes them into each
    /// newly-loaded scene's IApplicationServicesReceiver.
    ///
    /// Replaces the previous static ApplicationRuntime holder: same responsibilities, but as a real instance so
    /// there is no static mutable business state or static service-locator API anywhere in the app-lifecycle
    /// path. The one static field below is a duplicate-detection pointer only — the standard Unity
    /// DontDestroyOnLoad singleton idiom — never a public static accessor for services or business logic; every
    /// consumer still only ever receives services explicitly, either as the return value here or pushed through
    /// IApplicationServicesReceiver.</summary>
    public sealed class ApplicationCompositionRoot : MonoBehaviour
    {
        private static ApplicationCompositionRoot _instance;

        /// <summary>The game UI is English only: pin the invariant culture before any scene loads, so a phone set to
        /// e.g. Vietnamese does not show "20 Thg 11 2026" or "3.815" (thousands dot) in English text, and every
        /// number / date format and parse behaves the same on every device. Nothing persisted depends on the device
        /// culture (saves are JsonUtility, which is culture-invariant).</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void PinInvariantCulture()
        {
            System.Globalization.CultureInfo invariant = System.Globalization.CultureInfo.InvariantCulture;
            System.Globalization.CultureInfo.DefaultThreadCurrentCulture = invariant;
            System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = invariant;
            System.Globalization.CultureInfo.CurrentCulture = invariant;
            System.Globalization.CultureInfo.CurrentUICulture = invariant;
        }

        private LevelLaunchContext _levelLaunchContext;
        private PlayerProfileService _playerProfileService;
        private SettingsService _settingsService;
        private AlienDefense.Audio.GalacticAudio _audio;
        private SaveFileRepository _saveRepository;
        private AccountSaveStore _accountStore;
        private AlienDefense.Online.Accounts.AccountFeatureGates _accountGates;
        private AlienDefense.Online.Accounts.AccountSessionCoordinator _accounts;
        private LevelCatalog _levelCatalog;
        private TowerCatalog _towerCatalog;
        private AlienDefense.Meta.MetaItemCatalog _metaItemCatalog;
        private AlienDefense.Base.BaseBuildingCatalog _baseBuildingCatalog;
        private AlienDefense.Meta.MetaContentCatalog _metaContent;
        private SceneTransitionService _sceneTransition;

        /// <summary>Lives as long as the app, like the profile: the services bundle is rebuilt on every scene load
        /// (BindSceneTransition), and a fresh queue there would drop the rewards a level hands to MainMenu.</summary>
        private readonly PendingRewardPresentation _pendingRewards = new PendingRewardPresentation();

        /// <summary>Same lifetime, same reason: the note a won level leaves for MainMenu's chest reveal.</summary>
        private readonly PendingObjectiveReveal _pendingObjectiveReveal = new PendingObjectiveReveal();

        /// <summary>Same lifetime, same reason: the victory panel's "open Missions" request and the "new personal
        /// best" note for MainMenu.</summary>
        private readonly PendingMenuIntent _menuIntent = new PendingMenuIntent();
        private readonly AlienDefense.Leaderboards.PersonalBestNote _personalBestNote = new AlienDefense.Leaderboards.PersonalBestNote();
        private AlienDefense.Economy.PlayEnergyService _playEnergy;
        private AlienDefense.Progression.PlayerLevelCurve _playerLevels = new AlienDefense.Progression.PlayerLevelCurve();

        /// <summary>One authentication service for the whole process (scene loads only rebuild the bundle around it).</summary>
        private AlienDefense.Online.Authentication.PlayerAuthenticationService _playerAuthentication;

        /// <summary>App-lifetime online board adapter (its session cache must survive scene loads).</summary>
        private AlienDefense.Online.Leaderboards.UgsLeaderboardAdapter _onlineLeaderboard;

        /// <summary>App-lifetime commander name (Unity Player Names), mirrored into the local profile.</summary>
        private AlienDefense.Online.Identity.PlayerDisplayNameService _playerNames;

        /// <summary>App-lifetime Galactic Alliance (UGS Friends) + its ranking provider.</summary>
        private AlienDefense.Online.Friends.GalacticFriendsService _friends;
        private AlienDefense.Leaderboards.IFriendsProvider _friendsProvider;

        /// <summary>Global Friends / directory / public profiles; null where the feature gate is off (production).</summary>
        private AlienDefense.Online.Social.SocialService _social;

        /// <summary>Phase 4: events / game modes / LiveOps config / analytics. App-lifetime.</summary>
        private AlienDefense.LiveOps.LiveOpsHub _liveOps;

        public ApplicationServices Services { get; private set; }

        /// <summary>Creates and initializes the one application root if it doesn't exist yet. Safe to call on
        /// every Bootstrap pass — BootstrapLoadContext.ShouldInitializeApplication already gates this to cold
        /// boot only, and this stays idempotent regardless so a live instance is always reused as-is.</summary>
        public static ApplicationCompositionRoot EnsureInitialized(LevelCatalog levelCatalog, PlayerProfileDefaults playerProfileDefaults, TowerCatalog towerCatalog = null, AlienDefense.Meta.MetaItemCatalog metaItemCatalog = null, AlienDefense.Base.BaseBuildingCatalog baseBuildingCatalog = null, AlienDefense.Meta.MetaContentCatalog metaContent = null)
        {
            if (_instance != null)
            {
                return _instance;
            }

            var rootObject = new GameObject(nameof(ApplicationCompositionRoot));
            var root = rootObject.AddComponent<ApplicationCompositionRoot>();
            root.Initialize(levelCatalog, playerProfileDefaults, towerCatalog, metaItemCatalog, baseBuildingCatalog, metaContent);
            return root;
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Debug.LogWarning("[ApplicationCompositionRoot] Duplicate instance detected; destroying the new one.", this);
                Destroy(gameObject);
                return;
            }

            _instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void Initialize(LevelCatalog levelCatalog, PlayerProfileDefaults playerProfileDefaults, TowerCatalog towerCatalog, AlienDefense.Meta.MetaItemCatalog metaItemCatalog, AlienDefense.Base.BaseBuildingCatalog baseBuildingCatalog, AlienDefense.Meta.MetaContentCatalog metaContent)
        {
            Time.timeScale = 1f;

            _levelCatalog = levelCatalog;
            _towerCatalog = towerCatalog;
            _metaItemCatalog = metaItemCatalog;
            _baseBuildingCatalog = baseBuildingCatalog;
            _metaContent = metaContent;
            _levelLaunchContext = new LevelLaunchContext();

            string firstLevelId = levelCatalog != null && levelCatalog.Count > 0 ? levelCatalog.GetEntry(0).LevelId : null;
            // GALACTIC IDENTITY 10: where account-bound save is enabled (development today) the save lives in
            // Saves/<env>/players/<key> and follows the authenticated Player ID; elsewhere the single legacy save is used
            // exactly as before (production data is not moved until the owner approves).
            _accountGates = AlienDefense.Online.Accounts.AccountFeatureGates.For(AlienDefense.Online.UgsEnvironment.Selected);
            _saveRepository = new SaveFileRepository();
            SaveService saveService;
            if (_accountGates.AccountBoundSave)
            {
                _accountStore = new AccountSaveStore(null, AlienDefense.Online.UgsEnvironment.Selected, log: message => Debug.Log(message));
                saveService = _accountStore.OpenStartup();
                Debug.Log("[Accounts] Account-bound save ON (" + AlienDefense.Online.UgsEnvironment.Selected + "), startup slot: " + _accountStore.CurrentKind);
            }
            else
            {
                saveService = new SaveService(_saveRepository);
            }

            PlayerProfileSaveData profileData = saveService.LoadOrCreateDefault(playerProfileDefaults, firstLevelId);
            _playerProfileService = new PlayerProfileService(saveService, profileData);
            _settingsService = new SettingsService(_playerProfileService);
            // Galactic Audio lives on this DontDestroyOnLoad object: music carries across scenes, settings drive the buses
            _audio = gameObject.AddComponent<AlienDefense.Audio.GalacticAudio>();
            _audio.Configure(metaContent != null ? metaContent.Audio : null);
            _settingsService.AttachGalacticAudio(_audio);
            _audio.PlayMusic(AlienDefense.Audio.MusicCue.Loading);
            _playEnergy = playerProfileDefaults != null
                ? new AlienDefense.Economy.PlayEnergyService(_playerProfileService, playerProfileDefaults.MaxPlayEnergy,
                    playerProfileDefaults.PlayEnergyCostPerLevel, playerProfileDefaults.PlayEnergyRegenMinutes)
                : new AlienDefense.Economy.PlayEnergyService(_playerProfileService, 60, 5, 8f);
            if (playerProfileDefaults != null)
            {
                _playerLevels = new AlienDefense.Progression.PlayerLevelCurve(playerProfileDefaults.XpForLevel2,
                    playerProfileDefaults.XpIncreasePerLevel, playerProfileDefaults.MaxPlayerLevel);
            }

            Application.focusChanged += HandleFocusChanged;
            Application.quitting += HandleQuitting;
            SceneManager.sceneLoaded += HandleSceneLoaded;

            // Local services first (the save is already loaded above); authentication runs in the background and the
            // game never waits for it - offline play keeps working whatever the result.
            // Google Play Games (platform + server code) and Google account ("Continue with Google" ID token).
            var playGames = new AlienDefense.Online.Authentication.GooglePlayGamesAuthProvider();
            _playerAuthentication = new AlienDefense.Online.Authentication.PlayerAuthenticationService(
                new AlienDefense.Online.Authentication.UnityAuthenticationBackend(),
                new AlienDefense.Online.Authentication.IExternalAuthProvider[] { playGames, new AlienDefense.Online.Authentication.GoogleAccountAuthProvider() },
                log: message => Debug.Log(message));

            // Online Galactic board: reads with the auth service above (never signs in itself). Scores are written
            // ONLY through the Cloud Code script, and only when LeaderboardConfig enables trusted submission.
            AlienDefense.Leaderboards.LeaderboardConfig boardConfig = _metaContent != null ? _metaContent.Leaderboard : null;
            if (boardConfig != null && !string.IsNullOrEmpty(boardConfig.OnlineCampaignBoardId))
            {
                string environment = AlienDefense.Online.UgsEnvironment.Selected;
                bool submit = boardConfig.FormulaApproved && boardConfig.IsSubmissionEnabledFor(environment);
                AlienDefense.Online.Leaderboards.ITrustedScoreSubmitter submitter = submit
                    ? new AlienDefense.Online.Leaderboards.CloudCodeScoreSubmitter(boardConfig.FormulaVersion, log: message => Debug.Log(message))
                    : new AlienDefense.Online.Leaderboards.UnavailableTrustedScoreSubmitter();
                _onlineLeaderboard = new AlienDefense.Online.Leaderboards.UgsLeaderboardAdapter(_playerAuthentication,
                    new AlienDefense.Online.Leaderboards.UnityLeaderboardsBackend(), submitter,
                    boardConfig.OnlineCampaignBoardId, boardConfig.OnlineTopLimit, log: message => Debug.Log(message),
                    submissionEnvironment: environment, seasonBoardId: boardConfig.OnlineSeasonBoardId,
                    seasonEnabled: submit && boardConfig.IsSeasonEnabledFor(environment));
                Debug.Log("[Leaderboard] UGS environment '" + environment + "', score submission " + (submit ? "ENABLED" : "disabled"));
            }

            // One commander name for every screen: read from Unity Player Names after sign-in, cached per Player ID.
            _playerNames = new AlienDefense.Online.Identity.PlayerDisplayNameService(_playerAuthentication,
                new AlienDefense.Online.Identity.UnityPlayerNameBackend(), _playerProfileService,
                new AlienDefense.Online.Identity.PlayerPrefsNameCache(AlienDefense.Online.UgsEnvironment.Selected), log: message => Debug.Log(message),
                identityEvents: _playerAuthentication);

            // Account-bound save follows the authenticated Player ID (sign-in, sign out, returning sign-in).
            PlayerProfileDefaults defaultsForAccounts = playerProfileDefaults;
            _accounts = new AlienDefense.Online.Accounts.AccountSessionCoordinator(_playerAuthentication, _playerAuthentication, _playerProfileService,
                _accountStore, () =>
                {
                    PlayerProfileSaveData fresh = PlayerProfileDefaultsFactory.CreateDefault(defaultsForAccounts, firstLevelId);
                    ProfileIdentityUtility.EnsureDisplayIdentity(fresh);
                    return fresh;
                }, _accountGates, _playerNames, log: message => Debug.Log(message));
            _accounts.AccountChanged += HandleAccountChanged;
            _accounts.SwitchStarting += HandleSwitchStarting;
            if (_accountGates.CloudProgress && _accountStore != null)
            {
                _accounts.CloudProgress = new AlienDefense.Online.Accounts.CloudProgressService(_playerAuthentication, _playerProfileService,
                    () => _accounts.Epoch, new AlienDefense.Online.Accounts.CloudCodeProgressBackend(), true, log: message => Debug.Log(message));
            }
            if (_accountStore != null && _accountStore.CurrentKind == AccountSlotKind.Pending) _playerNames.EnsureGuestName();

            // Galactic Alliance. Where Social is enabled (development) its writes go through galactic_social and the lists are
            // loaded after sign-in for the request badge; elsewhere nothing is requested until the Friends screen opens.
            bool socialEnabled = AlienDefense.Online.Social.SocialFeatureGates.IsEnabledFor(AlienDefense.Online.UgsEnvironment.Selected);
            var friendsBackend = new AlienDefense.Online.Friends.UnityFriendsBackend(withPresence: socialEnabled);
            if (socialEnabled)
            {
                var sessions = new AlienDefense.Online.Social.SocialSessionCoordinator(_playerAuthentication);
                var gateway = new AlienDefense.Online.Social.SocialGateway(new AlienDefense.Online.Social.CloudCodeSocialBackend(), sessions, true, log: message => Debug.Log(message));
                _friends = new AlienDefense.Online.Friends.GalacticFriendsService(_playerAuthentication,
                    new AlienDefense.Online.Social.ServerFriendsBackend(friendsBackend, gateway), _playerNames, log: message => Debug.Log(message));
                _social = new AlienDefense.Online.Social.SocialService(sessions, gateway, _friends, friendsBackend, friendsBackend,
                    BuildSocialSnapshot, new AlienDefense.Online.Social.PlayerPrefsSocialStore(AlienDefense.Online.UgsEnvironment.Selected), message => Debug.Log(message),
                    AlienDefense.Online.Social.SocialFeatureGates.GiftsEnabledFor(AlienDefense.Online.UgsEnvironment.Selected) && _playEnergy != null
                        ? new AlienDefense.Online.Social.ProfileGiftEnergySink(_playerProfileService, _playEnergy,
                            () => _accounts == null || _accounts.IsSwitching || _accounts.RecoveryRequired)
                        : null);
                _playerNames.NameChanged += HandleNameChanged;
                // Gift claims count for missions once per applied transaction (EnergyReceived is raised only for a ledger apply).
                _social.Gifts.EnergyReceived += amount =>
                    Services?.Missions?.RecordMetaAction(AlienDefense.Missions.MissionObjective.GiftsClaimed, System.Math.Max(1, amount / 2));
            }
            else
            {
                _friends = new AlienDefense.Online.Friends.GalacticFriendsService(_playerAuthentication, friendsBackend, _playerNames, log: message => Debug.Log(message));
            }

            // Friends ranking reads scores server-side (Cloud Code get_friends_scores) - only where that script is enabled.
            if (boardConfig != null && boardConfig.IsFriendsRankingEnabledFor(AlienDefense.Online.UgsEnvironment.Selected))
            {
                _friendsProvider = new AlienDefense.Online.Friends.FriendsLeaderboardProvider(_friends,
                    new AlienDefense.Online.Leaderboards.CloudCodeScoreSubmitter(boardConfig.FormulaVersion, log: message => Debug.Log(message)),
                    _playerAuthentication, "alltime");
            }

            // Phase 4 LiveOps: events + game modes (development only), config with last-known-good, analytics (consent-gated).
            _liveOps = new AlienDefense.LiveOps.LiveOpsHub(AlienDefense.Online.UgsEnvironment.Selected, _metaContent != null ? _metaContent.GameModes : null,
                _playerAuthentication, _social != null ? _social.Sessions : null, _playerProfileService,
                () => _accounts == null || _accounts.IsSwitching || _accounts.RecoveryRequired, message => Debug.Log(message));
            _liveOps.Start();

            // Pending victories are re-sent once the player is (re)signed in - one attempt per sign-in, never a loop.
            _playerAuthentication.StateChanged += HandleAuthStateChanged;

            RebuildServicesBundle();

            Debug.Log("[ApplicationCompositionRoot] Initialized application services.", this);
            _ = _playerAuthentication.InitializeAsync(); // never faults: failures become Offline / Failed states
            // Play Games PLATFORM sign-in: once per app run (this root is the single DontDestroyOnLoad instance). Google
            // shows its own welcome banner; the Unity Player ID is never touched by it. No-op outside Android ALIEN_GPGS.
            playGames.StartAutomaticSignIn();
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _playerProfileService?.Tick(dt);
            _playerAuthentication?.Tick(dt);
            if (_accounts == null || !_accounts.IsSwitching) _social?.Tick(); // nothing is published while the account changes
        }

        /// <summary>Presence only (heartbeats stop, Offline is published); a focus loss for a system dialog is not a pause.</summary>
        private void OnApplicationPause(bool paused)
        {
            if (_instance == this) _social?.SetForeground(!paused);
        }

        private void HandleSwitchStarting() => _social?.Presence.PublishOfflineNow();

        private void HandleNameChanged() => _social?.Profiles.MarkDirty();

        /// <summary>The real statistics published on the public profile - only while the loaded save belongs to that Player ID.
        /// Never contains currency, inventory, purchases, e-mail or any Google data; a Google display name is only public
        /// through the consented Player Name the server reads itself.</summary>
        private AlienDefense.Online.Social.SocialSnapshot BuildSocialSnapshot(string playerId)
        {
            ApplicationServices s = Services;
            PlayerProfileService profile = _playerProfileService;
            if (s == null || profile == null || _accounts == null || _accounts.IsSwitching || _accounts.RecoveryRequired) return null;
            if (string.IsNullOrEmpty(playerId) || profile.OwnerPlayerId != playerId || profile.SavesSuspended) return null;
            AlienDefense.Leaderboards.PlayerPublicProfile campaign = s.Leaderboard != null && s.Leaderboard.IsAvailable ? s.Leaderboard.GetCurrentPlayerProfile() : null;
            bool typedName = profile.NameSource == CommanderNameSource.Custom || profile.NameSource == CommanderNameSource.GuestRandom;
            return new AlienDefense.Online.Social.SocialSnapshot
            {
                avatarId = profile.AvatarId,
                displayName = typedName && profile.DisplayName != null && profile.DisplayName.Length <= 64 ? profile.DisplayName : string.Empty,
                level = s.PlayerLevels.Evaluate(profile.PlayerExperience).Level,
                power = AlienDefense.Meta.PlayerPowerCalculator.Compute(profile, s.TowerCatalog, s.BaseProgression, s.Inventory),
                highestLevel = campaign != null ? campaign.HighestLevelCleared : -1,
                levelsCompleted = profile.GetCompletedLevelCount(),
                victories = campaign != null ? campaign.TotalWins : -1,
                zombies = profile.ZombiesKilled,
                achievements = campaign != null && s.Missions != null ? campaign.AchievementsUnlocked : -1
            };
        }

        /// <summary>Called by SceneServicesHost.BindApplicationRoot right after each scene loads — rebinds
        /// Services to that scene's own SceneTransitionService instance (SceneTransitionService is scene-scoped,
        /// rebuilt per scene, not itself DontDestroyOnLoad).</summary>
        public void BindSceneTransition(SceneTransitionService sceneTransition)
        {
            _sceneTransition = sceneTransition;
            RebuildServicesBundle();
        }

        public void InitializeSaveDebugControls(SaveDebugControls saveDebugControls)
        {
            if (saveDebugControls == null)
            {
                return;
            }

            saveDebugControls.Initialize(_playerProfileService, _saveRepository);
        }

        public void FlushPendingSave()
        {
            _playerProfileService?.FlushPendingSave();
        }

        private void RebuildServicesBundle()
        {
            Services?.Mail?.Dispose(); // the previous bundle's mailbox stops listening to the profile
            Services?.Wallet?.Dispose();
            Services = new ApplicationServices(_sceneTransition, _levelLaunchContext, _levelCatalog, _playerProfileService,
                _settingsService, _towerCatalog, _pendingRewards, _playEnergy, _playerLevels, _metaItemCatalog, _baseBuildingCatalog,
                _pendingObjectiveReveal, _metaContent, _menuIntent, _personalBestNote, _playerAuthentication, _onlineLeaderboard, _playerNames, _friends, _friendsProvider,
                _accounts, _social, _liveOps);
            Services.Audio = _audio;
        }

        /// <summary>Another account's save became active (sign out / returning sign-in / session replaced): rebuild the
        /// services bundle and reload the menu so no screen keeps showing the previous account's data. Inside a level the
        /// reload waits for the return to the menu (that reload re-reads everything anyway).</summary>
        private void HandleAccountChanged()
        {
            _liveOps?.HandleAccountChanged(); // a ticket of the previous account never starts
            RebuildServicesBundle();
            _ = _accounts?.CloudProgress?.SyncAsync();
            Scene active = SceneManager.GetActiveScene();
            if (active.name == SceneNames.MainMenu) SceneManager.LoadScene(SceneNames.MainMenu);
        }

        private void HandleAuthStateChanged(AlienDefense.Online.Authentication.PlayerAuthState state)
        {
            if (_playerAuthentication != null && _playerAuthentication.IsAuthorized)
            {
                Services?.Leaderboard?.FlushSubmissions();
                _ = _accounts?.CloudProgress?.SyncAsync(); // single flight; only the account-bound save of this Player ID
            }
        }

        private void HandleFocusChanged(bool hasFocus)
        {
            if (!hasFocus)
            {
                FlushPendingSave();
                return;
            }

            _playerAuthentication?.HandleApplicationResume();
        }

        private void HandleQuitting()
        {
            FlushPendingSave();
        }

        /// <summary>Pushes this app root down into a freshly loaded scene: finds SceneServicesHost and
        /// IApplicationServicesReceiver within that scene's own object graph only (GetComponentInChildren scoped
        /// to scene.GetRootGameObjects(), never a global Find/FindObjectOfType) and hands each what it needs.</summary>
        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name == SceneNames.Bootstrap)
            {
                return;
            }

            if (_audio != null)
            {
                _audio.StopWorldSounds(); // nothing from the previous scene keeps sounding
                if (IsMenuScene(scene.name)) _audio.PlayMusic(AlienDefense.Audio.MusicCue.MainMenu);
                AlienDefense.Audio.SceneAudioHooks.Wire(scene, _audio);
            }

            LoadingOverlayCleanup.DestroyAllRuntimeInstances();
            _social?.SetInBattle(!IsMenuScene(scene.name));
            _liveOps?.SetInBattle(!IsMenuScene(scene.name)); // LiveOps config is pinned while a battle runs
            _liveOps?.Diagnostics.SetScene(scene.name);

            GameObject[] rootObjects = scene.GetRootGameObjects();

            SceneServicesHost host = null;
            IApplicationServicesReceiver receiver = null;

            for (int i = 0; i < rootObjects.Length && (host == null || receiver == null); i++)
            {
                if (host == null)
                {
                    host = rootObjects[i].GetComponentInChildren<SceneServicesHost>(true);
                }

                if (receiver == null)
                {
                    receiver = rootObjects[i].GetComponentInChildren<IApplicationServicesReceiver>(true);
                }
            }

            host?.BindApplicationRoot(this);
            receiver?.ReceiveApplicationServices(Services);
        }

        private static bool IsMenuScene(string name) => name == SceneNames.MainMenu || name == SceneNames.LevelSelection || name == SceneNames.Upgrade ||
            name == SceneNames.Base || name == SceneNames.Defense || name == SceneNames.Shop;

        private void OnDestroy()
        {
            if (_instance != this)
            {
                return;
            }

            SceneManager.sceneLoaded -= HandleSceneLoaded;
            Application.focusChanged -= HandleFocusChanged;
            Application.quitting -= HandleQuitting;
            _playerProfileService?.FlushPendingSave();
            if (_accounts != null)
            {
                _accounts.AccountChanged -= HandleAccountChanged;
                _accounts.SwitchStarting -= HandleSwitchStarting;
                _accounts.Dispose();
            }

            if (_playerAuthentication != null) _playerAuthentication.StateChanged -= HandleAuthStateChanged;
            if (_playerNames != null) _playerNames.NameChanged -= HandleNameChanged;
            _liveOps?.Dispose();
            _social?.Dispose();
            _friends?.Dispose();
            _playerNames?.Dispose();
            _onlineLeaderboard?.Dispose();
            _playerAuthentication?.Dispose(); // stops retries and unhooks SDK events; the session token stays cached
            _instance = null;
        }
    }
}
