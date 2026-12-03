using System;
using AlienDefense.Core;
using AlienDefense.Economy;
using AlienDefense.Meta;
using AlienDefense.Save;
using AlienDefense.UI.MainMenu;
using UnityEngine;

namespace AlienDefense.UI.Profile
{
    /// <summary>Opens / closes the Player Profile screen and fills it with real data. Cascaded from MainMenuPresenter
    /// (Initialize), opened by the TopHUD avatar. Everything is read from the existing services, nothing is
    /// invented or hard-coded:
    ///  - name / ID / avatar / lifetime stats: PlayerProfileService (save; TotalTowerDamage + ZombiesKilled are
    ///    lifetime counters written by CareerStatisticsTracker during levels),
    ///  - level: PlayerLevels curve on lifetime XP (same as the TopHUD badge),
    ///  - energy: PlayEnergyService (regenerating play energy, current / max),
    ///  - power: PlayerPowerCalculator (same formula as the TopHUD),
    ///  - central building: BaseProgression level of the catalog's central building,
    ///  - campaign mission: the highest unlocked campaign level number (unchanged semantics).
    /// The 3D UFO is the shared menu preview (ProfileUfoPreviewController) - the same model, saucer stage and
    /// equipped parts as the Inventory. No Update, no polling: refreshed on open, on tab switch and after a rename.
    /// The scene layout is built by ProfileScreenBuilder (menu AlienDefense/Setup/44).</summary>
    public sealed class ProfilePresenter : MonoBehaviour
    {
        [SerializeField] private ProfileView _view;
        [SerializeField] private ProfileUfoPreviewController _ufoPreview;
        [SerializeField] private ProfileBottomBarView _bottomBar;
        [SerializeField] private ProfileSettingsView _settings;

        /// <summary>The Settings page (MainMenuPresenter hooks its Account button to the Account Center).</summary>
        public ProfileSettingsView Settings => _settings;
        [SerializeField] private GameObject _menuContentRoot;
        [SerializeField] private GameObject _topHudRoot;
        [SerializeField] private GameObject _bottomNavigationRoot;
        [SerializeField] private Sprite _defaultAvatarSprite;
        [Tooltip("Edit Profile popup host (Galactic Commanders Collection): avatar portrait + change-avatar button. Set by AlienDefense/Cosmetics/4.")]
        [SerializeField] private AlienDefense.UI.Social.SocialMenuPresenter _socialMenu;
        [Tooltip("Animated avatar + frame on the card (built by AlienDefense/Cosmetics/4).")]
        [SerializeField] private AlienDefense.UI.Social.CosmeticAvatarView _cardCosmetic;
        [SerializeField] private AlienDefense.UI.Social.CosmeticArtLibrary _cosmeticArt;

        [SerializeField]
        [Tooltip("Galactic Identity (menu 48): Edit Name opens its name editor (private + Leaderboard name, Randomize / Use Google Name). Empty = the simple popup below.")]
        private AlienDefense.UI.Account.AccountCenterPresenter _accountCenter;

        [SerializeField, Min(0.3f)]
        [Tooltip("How much of the hero picture the UFO fills (larger = bigger UFO).")]
        private float _ufoFrameFill = 1.05f;

        private ApplicationServices _services;
        private bool _isOpen;
        private bool _wired;
        private bool _menuContentWasActive = true;
        private bool _topHudWasActive = true;
        private bool _bottomNavWasActive = true;

        public bool IsOpen => _isOpen;

        public void Configure(ProfileView view, ProfileUfoPreviewController ufoPreview, ProfileBottomBarView bottomBar,
            ProfileSettingsView settings, GameObject menuContentRoot, GameObject topHudRoot, GameObject bottomNavigationRoot,
            Sprite defaultAvatarSprite)
        {
            _view = view;
            _ufoPreview = ufoPreview;
            _bottomBar = bottomBar;
            _settings = settings;
            _menuContentRoot = menuContentRoot;
            _topHudRoot = topHudRoot;
            _bottomNavigationRoot = bottomNavigationRoot;
            _defaultAvatarSprite = defaultAvatarSprite;
        }

        public void Initialize(ApplicationServices services)
        {
            _services = services;
            if (_settings != null) _settings.PlayerIdSource = AuthPlayerId; // the real Unity Authentication id, never the save id
            if (_view == null)
            {
                Debug.LogError("[ProfilePresenter] No ProfileView - run AlienDefense/Setup/44. Build Player Profile Screen.", this);
                return;
            }

            _settings?.Bind(services?.SettingsService, services?.PlayerProfileService);
            if (_wired)
            {
                return;
            }

            _wired = true;
            _view.EditNameClicked += HandleEditNameClicked;
            _view.EditAvatarClicked += HandleEditAvatarClicked;
            if (_socialMenu != null) _socialMenu.CosmeticsChanged += HandleCosmeticsChanged;
            _view.CopyIdClicked += HandleCopyIdClicked;
            if (_view.EditNamePopup != null)
            {
                _view.EditNamePopup.Cancelled += HandleEditNameCancelled;
                _view.EditNamePopup.Saved += HandleEditNameSaved;
            }

            if (_bottomBar != null)
            {
                _bottomBar.BackClicked += Close;
                _bottomBar.ProfileClicked += ShowProfilePage;
                _bottomBar.SettingsClicked += ShowSettingsPage;
            }

            if (_settings != null)
            {
                _settings.ToastRequested += HandleToast;
            }

            _names = services != null ? services.PlayerNames : null;
            if (_names != null)
            {
                _names.NameChanged += HandleNameChanged; // the name on the card follows Google / edits / guest names live
            }
        }

        private AlienDefense.Online.Identity.IPlayerDisplayNameService _names;

        private void HandleNameChanged()
        {
            if (this != null && _isOpen && _view != null)
            {
                RefreshAll();
            }
        }

        private void OnDestroy()
        {
            if (!_wired)
            {
                return;
            }

            if (_socialMenu != null) _socialMenu.CosmeticsChanged -= HandleCosmeticsChanged;

            if (_view != null)
            {
                _view.EditNameClicked -= HandleEditNameClicked;
                _view.CopyIdClicked -= HandleCopyIdClicked;
                _view.EditAvatarClicked -= HandleEditAvatarClicked;
                if (_view.EditNamePopup != null)
                {
                    _view.EditNamePopup.Cancelled -= HandleEditNameCancelled;
                    _view.EditNamePopup.Saved -= HandleEditNameSaved;
                }
            }

            if (_bottomBar != null)
            {
                _bottomBar.BackClicked -= Close;
                _bottomBar.ProfileClicked -= ShowProfilePage;
                _bottomBar.SettingsClicked -= ShowSettingsPage;
            }

            if (_settings != null)
            {
                _settings.ToastRequested -= HandleToast;
            }

            if (_names != null)
            {
                _names.NameChanged -= HandleNameChanged;
            }
        }

        // ------------------------------------------------------------------ open / close

        public void Open()
        {
            if (_view == null || _isOpen)
            {
                return;
            }

            _isOpen = true;
            CaptureMenuVisibility();
            SetMenuVisible(false);
            _view.EditNamePopup?.Hide();
            _view.ShowPage(false, false);
            _bottomBar?.SetProfileSelected(true);
            RefreshAll();
            _view.PlayOpen();
            ShowUfo();
        }

        public void Close()
        {
            if (!_isOpen || _view == null)
            {
                return;
            }

            _view.EditNamePopup?.Hide();
            _settings?.HidePopup();
            _ufoPreview?.Hide();
            _view.PlayClose(() =>
            {
                RestoreMenuVisibility();
                _isOpen = false;
            });
        }

        /// <summary>Android back: closes a popup first, then leaves Settings, then the screen. True = handled.</summary>
        public bool TryHandleBack()
        {
            if (!_isOpen)
            {
                return false;
            }

            if (_view.EditNamePopup != null && _view.EditNamePopup.gameObject.activeSelf)
            {
                _view.EditNamePopup.Hide();
                return true;
            }

            if (_view.IsSettingsShown)
            {
                ShowProfilePage();
                return true;
            }

            Close();
            return true;
        }

        private void ShowProfilePage()
        {
            if (!_isOpen) return;
            _settings?.HidePopup();
            _bottomBar?.SetProfileSelected(true);
            RefreshAll();
            _view.ShowPage(false, true);
            ShowUfo();
        }

        private void ShowSettingsPage()
        {
            if (!_isOpen) return;
            _view.EditNamePopup?.Hide();
            _bottomBar?.SetProfileSelected(false);
            _settings?.Refresh();
            _view.ShowPage(true, true);
            _ufoPreview?.Hide(); // nothing 3D on the Settings page: the preview camera stops rendering
        }

        /// <summary>The player's current UFO: saucer stage and equipped parts are applied to the shared preview
        /// model (both are no-ops when already shown), then it renders into the hero picture.</summary>
        private void ShowUfo()
        {
            if (_ufoPreview == null)
            {
                return;
            }

            _ufoPreview.ApplyEvolutionIfChanged(_services?.UfoEvolution?.Current);
            _ufoPreview.ApplySaucer(_services?.Saucers?.Equipped); // the equipped saucer, never the Hangar selection
            _ufoPreview.ApplyEquipment(_services?.Inventory);
            _ufoPreview.ShowShowcase(_ufoFrameFill);
        }

        private void HandleEditAvatarClicked()
        {
            if (_socialMenu != null) _socialMenu.OpenEditProfile();
        }

        /// <summary>The equipped avatar changed (server-confirmed): the profile card follows while it is visible.</summary>
        private void HandleCosmeticsChanged()
        {
            if (_view != null && _view.isActiveAndEnabled) RefreshAll();
        }

        // ------------------------------------------------------------------ data

        public void RefreshAll()
        {
            PlayerProfileService profile = _services?.PlayerProfileService;
            if (_view == null || profile == null)
            {
                return;
            }

            bool editable = _socialMenu != null && _socialMenu.CanEditCosmetics;
            Sprite avatar = editable && _socialMenu.EquippedAvatarSprite != null ? _socialMenu.EquippedAvatarSprite : _defaultAvatarSprite;
            _view.SetIdentity(_services.PlayerNames != null ? _services.PlayerNames.CommanderName : profile.DisplayName, AuthPlayerId() ?? "Not signed in", avatar, editable);
            if (_cardCosmetic != null && _cosmeticArt != null && _socialMenu != null)
            {
                string avatarId = _socialMenu.EquippedAvatarId, frameId = _socialMenu.EquippedFrameId;
                _cardCosmetic.Set(_cosmeticArt.Avatar(avatarId), _cosmeticArt.Frame(frameId));
                _cardCosmetic.Fx?.SetReducedMotion(profile.CurrentSettings.ReducedMotion); // Settings > Reduced Motion = static art
                _cardCosmetic.SetEffects(avatarId, frameId); // full tier on the own profile
            }
            _view.SetLevel(_services.PlayerLevels != null ? _services.PlayerLevels.Evaluate(profile.PlayerExperience).Level : 1);

            PlayEnergyService energy = _services.PlayEnergy;
            if (energy != null)
            {
                _view.SetEnergy(energy.GetCurrent(DateTime.UtcNow), energy.Max);
            }

            int power = PlayerPowerCalculator.Compute(profile, _services.TowerCatalog, _services.BaseProgression, _services.Inventory);
            _view.SetStats(
                CurrencyFormatter.Format(power),
                "Lv. " + CentralBuildingLevel(),
                CampaignMission(profile).ToString(),
                CurrencyFormatter.Format(profile.TotalTowerDamage),
                CurrencyFormatter.Format(profile.ZombiesKilled));
        }

        private int CentralBuildingLevel()
        {
            AlienDefense.Base.BaseProgressionService progression = _services?.BaseProgression;
            if (progression == null || progression.Catalog == null)
            {
                return 0;
            }

            return Mathf.Max(0, progression.GetLevel(progression.Catalog.CentralBuildingId));
        }

        /// <summary>The highest unlocked campaign level's number ("level_03" -> 3); completed count as a fallback.</summary>
        private static int CampaignMission(PlayerProfileService profile)
        {
            string id = profile.HighestUnlockedLevelId;
            if (!string.IsNullOrEmpty(id))
            {
                int underscore = id.LastIndexOf('_');
                if (underscore >= 0 && int.TryParse(id.Substring(underscore + 1), out int number))
                {
                    return Mathf.Max(1, number);
                }
            }

            return Mathf.Max(0, profile.GetCompletedLevelCount());
        }

        // ------------------------------------------------------------------ name / id

        private void HandleEditNameClicked()
        {
            if (_accountCenter != null && _accountCenter.IsAvailable && _accountCenter.HasNameEditor)
            {
                _accountCenter.OpenEditName(); // one name editor for the whole game
                return;
            }

            PlayerProfileService profile = _services?.PlayerProfileService;
            if (profile != null)
            {
                AlienDefense.Online.Identity.IPlayerDisplayNameService names = _services.PlayerNames;
                _view.EditNamePopup?.Show(names != null ? names.CommanderName : profile.DisplayName,
                    names != null ? AlienDefense.Online.Identity.CommanderNamePolicy.MaxLength : 0);
            }
        }

        private void HandleEditNameCancelled()
        {
            _view.EditNamePopup?.Hide();
        }

        private async void HandleEditNameSaved(string raw)
        {
            PlayerProfileService profile = _services?.PlayerProfileService;
            if (profile == null || _view.EditNamePopup == null)
            {
                return;
            }

            // Online builds: the commander name is the account's public name, renamed through the name service
            // (validated, rate-limited, mirrored into the profile). Offline it says so instead of diverging.
            AlienDefense.Online.Identity.IPlayerDisplayNameService names = _services.PlayerNames;
            if (names != null)
            {
                _view.EditNamePopup.SetError(null);
                _view.EditNamePopup.SetBusy(true);
                AlienDefense.Online.Identity.NameChangeResult result = await names.RenameAsync(raw);
                if (this == null || _view == null || _view.EditNamePopup == null) return; // screen closed meanwhile
                _view.EditNamePopup.SetBusy(false);
                if (!result.Succeeded)
                {
                    _view.EditNamePopup.SetError(result.Message);
                    return;
                }

                _view.EditNamePopup.Hide();
                RefreshAll();
                _view.ShowToast(result.Status == AlienDefense.Online.Identity.NameChangeStatus.Changed ? "Commander name updated!" : "Name unchanged.");
                return;
            }

            if (!profile.TrySetDisplayName(raw, out string error))
            {
                _view.EditNamePopup.SetError(error);
                return;
            }

            _view.EditNamePopup.Hide();
            RefreshAll();
            _view.ShowToast("Name saved!");
        }

        /// <summary>The Unity Authentication Player ID of the signed-in account (what support / admin mail targets). The local
        /// save's ProfileId is NOT a player identity and is never shown as one. Null while signed out / offline.</summary>
        private string AuthPlayerId()
        {
            var auth = _services?.PlayerAuthentication;
            return auth != null && auth.IsAuthorized && !string.IsNullOrEmpty(auth.PlayerId) ? auth.PlayerId : null;
        }

        private void HandleCopyIdClicked()
        {
            string id = AuthPlayerId();
            if (id == null)
            {
                _view.ShowToast("Sign in to get your Player ID.");
                return;
            }

            GUIUtility.systemCopyBuffer = id;
            _view.ShowToast("Player ID copied!");
        }

        private void HandleToast(string message)
        {
            _view?.ShowToast(message);
        }

        // ------------------------------------------------------------------ main menu chrome

        private void CaptureMenuVisibility()
        {
            _menuContentWasActive = _menuContentRoot == null || _menuContentRoot.activeSelf;
            _topHudWasActive = _topHudRoot == null || _topHudRoot.activeSelf;
            _bottomNavWasActive = _bottomNavigationRoot == null || _bottomNavigationRoot.activeSelf;
        }

        private void RestoreMenuVisibility()
        {
            if (_menuContentRoot != null) _menuContentRoot.SetActive(_menuContentWasActive);
            if (_topHudRoot != null) _topHudRoot.SetActive(_topHudWasActive);
            if (_bottomNavigationRoot != null) _bottomNavigationRoot.SetActive(_bottomNavWasActive);
        }

        private void SetMenuVisible(bool visible)
        {
            if (_menuContentRoot != null) _menuContentRoot.SetActive(visible);
            if (_topHudRoot != null) _topHudRoot.SetActive(visible);
            if (_bottomNavigationRoot != null) _bottomNavigationRoot.SetActive(visible);
        }
    }
}
