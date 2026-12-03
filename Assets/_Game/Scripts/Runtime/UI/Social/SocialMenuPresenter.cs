using System;
using AlienDefense.Core;
using AlienDefense.Online.Social;
using AlienDefense.Settings;
using AlienDefense.UI.Localization;
using AlienDefense.UI.MainMenu;
using AlienDefense.UI.Missions;
using UnityEngine;

namespace AlienDefense.UI.Social
{
    /// <summary>MainMenu entry point of the social screens (Friends Center, public profile, privacy, dialogs, badges, banners).
    /// Cascaded from MainMenuPresenter; everything it shows comes from ApplicationServices.Social. Where that is null
    /// (production today) every social entry point stays hidden. Lives in the menu scene only, so nothing social can pop up
    /// during a battle.</summary>
    public sealed class SocialMenuPresenter : MonoBehaviour
    {
        [SerializeField] private FriendsCenterView _center;
        [SerializeField] private PublicProfileView _profile;
        [SerializeField] private SocialPrivacyView _privacy;
        [SerializeField] private SocialDialogView _dialog;
        [SerializeField] private ProfileSocialView _profileScreen;
        [SerializeField] private FeatureButtonView _friendsButton;
        [SerializeField] private NotificationBadgeView _friendsBadge;
        [SerializeField] private RectTransform _railBackground;
        [SerializeField] private Sprite[] _avatars = Array.Empty<Sprite>();
        [SerializeField] private Sprite _friendsIcon;
        [SerializeField] private Sprite _errorIcon;

        [Header("Phase 3")]
        [SerializeField] private AchievementCenterView _honor;
        [SerializeField] private CosmeticArtLibrary _art;
        [Tooltip("Galactic Missions honor art (HonorBadges / Emblems / Frames): the same badge per honor id + tier in Missions, the profile showcase and the Hall of Honor.")]
        [SerializeField] private MissionArtworkCatalog _honorArtwork;
        [SerializeField] private UnityEngine.UI.Image _menuAvatarFrame;
        [SerializeField] private UnityEngine.UI.Button _honorsButton;
        [SerializeField] private NotificationBadgeView _honorsBadge;

        [Header("Galactic Commanders Collection")]
        [SerializeField] private EditProfileView _editProfile;
        [SerializeField] private UnityEngine.UI.Image _menuAvatar;
        [Tooltip("Main-menu HUD avatar + frame with the premium animations (replaces the plate + overlay frame when set).")]
        [SerializeField] private CosmeticAvatarView _menuCosmetic;

        /// <summary>Right rail plate with the Friends button (four rows) and without it (three rows, as on the left rail).</summary>
        public const float RailFullHeight = 622f, RailFullY = -966f, RailShortHeight = 472f, RailShortY = -891f;

        private SocialService _social;
        private SocialText _text;
        private TextLocalizer _localizer;
        private SettingsService _settings;
        private SettingsService _hudSettings;
        private FriendsCenterPresenter _centerPresenter;
        private PublicProfilePresenter _profilePresenter;
        private SocialPrivacyPresenter _privacyPresenter;
        private AchievementCenterPresenter _honorPresenter;
        private EditProfilePresenter _editPresenter;
        private AlienDefense.Save.PlayerProfileService _playerProfile;
        private AlienDefense.Missions.MissionService _missions;
        private Func<string, Sprite> _emblem;
        private Func<GalacticNotification, bool> _banner;
        private bool _ready;

        /// <summary>The player asked to edit their own name / avatar (the existing Profile screen does that).</summary>
        public event Action EditProfileRequested;
        public event Action EditNameRequested;

        public bool IsAvailable => _ready;

        /// <summary>The Edit Profile popup (avatars + frames) can be opened.</summary>
        public bool CanEditCosmetics => _editPresenter != null;

        /// <summary>The equipped avatar / frame changed (server-confirmed online, or saved on the device in local starter mode).</summary>
        public event Action CosmeticsChanged;

        /// <summary>Refreshes the coin / diamond HUD after a settled cosmetic purchase; set by MainMenuPresenter before Initialize.</summary>
        public Action WalletRefresh { get; set; }

        /// <summary>Portrait of the server-confirmed equipped avatar (the default until the first answer).</summary>
        public Sprite EquippedAvatarSprite => _art != null && _art.HasAvatars
            ? _art.Avatar(_editPresenter != null && _editPresenter.Known ? _editPresenter.EquippedAvatar : CosmeticCatalog.DefaultAvatar)
            : Avatar(0);

        /// <summary>Equipped cosmetic ids (defaults until this account's state is known - never another account's).</summary>
        public string EquippedAvatarId => _editPresenter != null && _editPresenter.Known ? _editPresenter.EquippedAvatar : CosmeticCatalog.DefaultAvatar;
        public string EquippedFrameId => _editPresenter != null && _editPresenter.Known ? _editPresenter.EquippedFrame : CosmeticCatalog.DefaultFrame;

        public void OpenEditProfile(bool frames = false)
        {
            if (!CanEditCosmetics) return;
            _editPresenter.Open(frames ? EditProfilePresenter.Tab.Frame : EditProfilePresenter.Tab.Avatar);
        }

        /// <summary>The Friends rail button (Phase 4 onboarding points at it). Null when not built.</summary>
        public RectTransform FriendsButtonRect => _friendsButton != null && _friendsButton.gameObject.activeInHierarchy ? (RectTransform)_friendsButton.transform : null;

        /// <summary>Phase 3 cosmetic art (frames for ranking rows).</summary>
        public CosmeticArtLibrary Art => _art;
        public bool IsOpen => (_editPresenter != null && _editPresenter.IsOpen) || _ready && (_centerPresenter.IsOpen || _profilePresenter.IsOpen || _privacyPresenter.IsOpen || _dialog.IsOpen || (_honorPresenter != null && _honorPresenter.IsOpen)
            || (_editPresenter != null && _editPresenter.IsOpen));

        /// <summary>Emblem of an achievement group (the Missions screen's sprites); set by MainMenuPresenter before Initialize.</summary>
        public Func<string, Sprite> EmblemResolver { get; set; }

        public void Initialize(ApplicationServices services, Func<GalacticNotification, bool> banner)
        {
            _social = services?.Social;
            _banner = banner;
            bool available = _social != null && _social.IsEnabled && _center != null && _profile != null && _privacy != null && _dialog != null;
            if (_friendsButton != null) _friendsButton.gameObject.SetActive(available);
            if (_profileScreen != null) _profileScreen.SetVisible(available);
            if (_menuAvatarFrame != null) _menuAvatarFrame.enabled = false;
            if (_honorsButton != null) _honorsButton.gameObject.SetActive(available && _honor != null);
            if (_railBackground != null)
            {
                _railBackground.sizeDelta = new Vector2(_railBackground.sizeDelta.x, available ? RailFullHeight : RailShortHeight);
                _railBackground.anchoredPosition = new Vector2(_railBackground.anchoredPosition.x, available ? RailFullY : RailShortY);
            }

            _localizer = services?.Localization;
            _text = new SocialText(_localizer != null ? (Func<string, string, string>)_localizer.Get : null);
            _playerProfile = services?.PlayerProfileService;
            // Edit Profile works with or without the social backend (local starter mode when it is off)
            if (_editProfile != null && _art != null && _editPresenter == null)
            {
                _localizer?.Apply(_editProfile.transform);
                _editPresenter = new EditProfilePresenter(_editProfile, available ? _social : null, _playerProfile, _art, _text, CosmeticToast, () => WalletRefresh?.Invoke());
                _editPresenter.Changed += HandleCosmeticsChanged;
            }

            if (_menuCosmetic != null && _hudSettings == null && services?.SettingsService != null)
            {
                _hudSettings = services.SettingsService; // both modes: the HUD avatar animates with or without the social backend
                _hudSettings.SettingsChanged += ApplyHudMotion;
                ApplyHudMotion(_hudSettings.Current);
            }

            if (!available)
            {
                RefreshFrame();
                return;
            }

            _settings = services.SettingsService;
            Transform[] roots = { _center.transform, _profile.transform, _privacy.transform, _dialog.transform, _honor != null ? _honor.transform : _dialog.transform };
            foreach (Transform root in roots) _localizer?.Apply(root);

            _centerPresenter = new FriendsCenterPresenter(_center, _social, services.PlayerNames, _text, _dialog, Avatar, Toast);
            _profilePresenter = new PublicProfilePresenter(_profile, _social, _text, _dialog, Avatar, services.LevelCatalog != null ? services.LevelCatalog.Count : 0, Toast);
            _privacyPresenter = new SocialPrivacyPresenter(_privacy, _social, services.PlayerNames, _text);
            _centerPresenter.ProfileRequested += _profilePresenter.Open;
            _centerPresenter.SelfProfileRequested += _profilePresenter.OpenSelf;
            _centerPresenter.PrivacyRequested += _privacyPresenter.Open;
            _profilePresenter.PrivacyRequested += _privacyPresenter.Open;
            _profilePresenter.EditProfileRequested += HandleEditProfile;
            _privacyPresenter.EditNameRequested += HandleEditName;

            // Phase 3: frames on rows, cosmetics on profiles, Hall of Honor, gift banners
            _missions = services.Missions;
            _emblem = group => _art != null && _art.Emblem(group) != null ? _art.Emblem(group) : EmblemResolver?.Invoke(group);
            if (_art != null) _center.List.FrameOf = _art.Frame;
            _profilePresenter.Art = _art;
            _profilePresenter.Emblem = _emblem;
            Func<string, AlienDefense.Missions.MissionTier, bool, Sprite> badge = _honorArtwork != null ? _honorArtwork.ResolveBadge : (Func<string, AlienDefense.Missions.MissionTier, bool, Sprite>)null;
            _profilePresenter.Badge = badge;
            if (_honor != null)
            {
                _honorPresenter = new AchievementCenterPresenter(_honor, _social, _missions, _art, _text, Avatar, _emblem) { Badge = badge };
                _profilePresenter.HonorsRequested += () => OpenHonors(HonorTab.Titles);
            }

            if (_honorsButton != null) _honorsButton.onClick.AddListener(() => OpenHonors(HonorTab.Achievements));
            _social.Gifts.GiftsArrived += HandleGiftsArrived;
            _social.Gifts.Changed += RefreshBadges;
            _social.Cosmetics.Unlocked += HandleUnlocked;
            _social.Cosmetics.Changed += RefreshFrame;
            _social.Profiles.Changed += RefreshFrame;
            if (_missions != null) _missions.Changed += RefreshBadges;

            _social.Notifications.PendingRequestsChanged += RefreshBadges;
            _social.Notifications.Raised += HandleSocialEvent;
            _social.Profiles.Changed += RefreshBadges;
            _social.Relationships.Changed += RefreshBadges;
            _social.Sessions.SessionChanged += HandleSession;
            if (_friendsButton != null)
            {
                _friendsButton.SetInteractable(true);
                _friendsButton.SetCountdown(null);
                _friendsButton.Clicked += OpenFriends;
            }

            if (_profileScreen != null)
            {
                _profileScreen.FriendsClicked += OpenFriends;
                _profileScreen.CopyClicked += HandleProfileCopy;
            }

            if (_settings != null)
            {
                ApplyMotion(_settings.Current);
                _settings.SettingsChanged += ApplyMotion;
            }

            _ready = true;
            RefreshBadges();
        }

        public void OpenFriends() => Open(null);

        public void Open(FriendsTab? tab)
        {
            if (!_ready) return;
            if (tab == null && _social.Notifications.PendingRequests.GetValueOrDefault() > 0 && !_centerPresenter.IsOpen && _social.Relationships.Friends.Count == 0) tab = FriendsTab.Requests;
            _centerPresenter.Open(tab);
        }

        /// <summary>Opens the public profile of a ranking row. False = this player cannot be addressed.</summary>
        public bool OpenProfile(string handle, string knownName)
        {
            if (!_ready || string.IsNullOrEmpty(handle)) return false;
            _profilePresenter.Open(handle, null, knownName);
            return true;
        }

        /// <summary>HALL OF HONOR (achievements, titles, frames).</summary>
        public void OpenHonors(HonorTab tab = HonorTab.Achievements)
        {
            if (_ready && _honorPresenter != null) _honorPresenter.Open(tab);
        }

        public void OpenOwnProfile()
        {
            if (_ready) _profilePresenter.OpenSelf();
        }

        /// <summary>A social banner was tapped.</summary>
        public void HandleBannerTapped()
        {
            if (!_ready) return;
            bool requests = _social.Notifications.PendingRequests.GetValueOrDefault() > 0;
            if (!requests && _social.Gifts.Claimable.GetValueOrDefault() > 0)
            {
                _centerPresenter.OpenGifts(true);
                return;
            }

            Open(requests ? FriendsTab.Requests : FriendsTab.Friends);
        }

        /// <summary>Android back: the topmost social layer closes first.</summary>
        public bool TryHandleBack()
        {
            if (_editPresenter != null && _editPresenter.IsOpen)
            {
                _editPresenter.Back(); // topmost: confirmation / reveal first, then the popup
                return true;
            }

            if (!_ready) return false;

            if (_dialog.IsOpen)
            {
                _dialog.Close();
                return true;
            }

            if (_privacyPresenter.IsOpen)
            {
                _privacyPresenter.Close();
                return true;
            }

            if (_profilePresenter.IsOpen && _honorPresenter != null && _honorPresenter.IsOpen)
            {
                _honorPresenter.Close(); // opened from the own profile: it is on top
                return true;
            }

            if (_profilePresenter.IsOpen)
            {
                _profilePresenter.Close();
                return true;
            }

            if (_honorPresenter != null && _honorPresenter.IsOpen)
            {
                _honorPresenter.Close();
                return true;
            }

            if (_centerPresenter.IsOpen && _center.IsOpen)
            {
                _centerPresenter.Close();
                return true;
            }

            return false;
        }

        private void Update()
        {
            if (!_ready) return;
            _centerPresenter.Tick();
            _profilePresenter.Tick();
            _honorPresenter?.Tick();
        }

        private void OnDestroy()
        {
            if (_hudSettings != null) _hudSettings.SettingsChanged -= ApplyHudMotion;
            _hudSettings = null;
            if (!_ready) return;
            _ready = false;
            _social.Notifications.PendingRequestsChanged -= RefreshBadges;
            _social.Notifications.Raised -= HandleSocialEvent;
            _social.Profiles.Changed -= RefreshBadges;
            _social.Relationships.Changed -= RefreshBadges;
            _social.Sessions.SessionChanged -= HandleSession;
            _social.Gifts.GiftsArrived -= HandleGiftsArrived;
            _social.Gifts.Changed -= RefreshBadges;
            _social.Cosmetics.Unlocked -= HandleUnlocked;
            _social.Cosmetics.Changed -= RefreshFrame;
            _social.Profiles.Changed -= RefreshFrame;
            if (_missions != null) _missions.Changed -= RefreshBadges;
            _honorPresenter?.Dispose();
            if (_friendsButton != null) _friendsButton.Clicked -= OpenFriends;
            if (_settings != null) _settings.SettingsChanged -= ApplyMotion;
            _centerPresenter.Dispose();
            _profilePresenter.Dispose();
            _privacyPresenter.Dispose();
            _social.Directory.CancelPending();
        }

        private Sprite Avatar(int id) => _art != null && _art.HasAvatars ? _art.Avatar(id) : _avatars.Length == 0 ? null : _avatars[Mathf.Clamp(id, 0, _avatars.Length - 1)];

        private void HandleCosmeticsChanged()
        {
            RefreshFrame();
            CosmeticsChanged?.Invoke();
        }

        private void CosmeticToast(string message, bool success)
        {
            if (string.IsNullOrEmpty(message)) return;
            Banner(_text.T("cos.banner", "PROFILE"), message, success || _errorIcon == null ? _friendsIcon : _errorIcon);
        }

        private void RefreshBadges()
        {
            if (!_ready) return;
            int? count = _social.Notifications.PendingRequests;
            int gifts = _social.Gifts.Claimable.GetValueOrDefault();
            int total = count.GetValueOrDefault() + gifts; // requests + gifts waiting: one number on the Friends button
            if (_friendsBadge != null)
            {
                if (total > 0) _friendsBadge.ShowCount(total);
                else _friendsBadge.Hide();
            }

            if (_honorsBadge != null)
            {
                int honors = _missions != null ? _missions.CountClaimable(AlienDefense.Missions.MissionCategory.Achievement) : 0;
                if (honors > 0) _honorsBadge.ShowCount(honors);
                else _honorsBadge.Hide();
            }

            if (_profileScreen == null) return;
            string code = _social.Profiles.FriendCode;
            // the bottom-bar tile says "Friends" only: the total friend count lives in the Friends Center header (n/limit);
            // the red badge is the real pending-request count (hidden at 0)
            string friends = _text.T("social.tile.title", "Friends");
            _profileScreen.Set(code ?? _text.T("social.code.loading", "Connecting..."), code != null, friends, count);
        }

        private void HandleSession(SocialSession session)
        {
            // another account (or none): close every social view and forget everything, before its first answer arrives
            _dialog.Close();
            _centerPresenter.ResetForAccount();
            _profilePresenter.ResetForAccount();
            _privacyPresenter.ResetForAccount();
            _honorPresenter?.ResetForAccount();
            RefreshBadges();
            RefreshFrame();
        }

        /// <summary>The main-menu avatar wears the equipped frame (server-confirmed only).</summary>
        private void RefreshFrame()
        {
            if (_art == null) return;
            bool known = _editPresenter != null ? _editPresenter.Known : _ready && _social.Cosmetics.IsLoaded;
            string frame = _editPresenter != null ? _editPresenter.EquippedFrame : _ready ? _social.Cosmetics.EquippedFrame : CosmeticCatalog.DefaultFrame;
            // never another account's portrait: until this account's answer arrives the default avatar is shown
            string avatar = known && _editPresenter != null ? _editPresenter.EquippedAvatar : CosmeticCatalog.DefaultAvatar;
            if (_menuCosmetic != null)
            {
                // animated HUD avatar (same art + effects as the Player Profile card), sized inside the HUD slot
                if (_menuAvatarFrame != null) _menuAvatarFrame.enabled = false;
                string shownFrame = known ? frame : CosmeticCatalog.DefaultFrame;
                _menuCosmetic.Set(_art.Avatar(avatar), _art.Frame(shownFrame));
                _menuCosmetic.SetEffects(avatar, shownFrame);
            }
            else if (_menuAvatarFrame != null)
            {
                _menuAvatarFrame.enabled = known;
                if (known) _menuAvatarFrame.sprite = _art.Frame(frame);
            }

            if (_menuAvatar != null && _art.HasAvatars) _menuAvatar.sprite = _art.Avatar(avatar);
        }

        private void ApplyHudMotion(AlienDefense.Save.GameSettings s) => _menuCosmetic?.Fx?.SetReducedMotion(s.ReducedMotion);

        private void HandleGiftsArrived(int count)
        {
            if (!_ready || (_centerPresenter.IsOpen && _centerPresenter.Tab == FriendsTab.Gifts)) return;
            Banner(_text.T("social.banner.gift", "ENERGY GIFT!"), count == 1 ? _text.T("social.banner.gift.one", "A friend sent you energy. Tap to claim.")
                : _text.F("social.banner.gift.many", "{0} energy gifts are waiting. Tap to claim.", count), _art != null && _art.GiftChest != null ? _art.GiftChest : _friendsIcon);
        }

        private void HandleUnlocked(System.Collections.Generic.IReadOnlyList<CosmeticDefinition> items)
        {
            if (!_ready) return;
            foreach (CosmeticDefinition d in items)
            {
                Banner(d.Kind == CosmeticKind.Title ? _text.T("honor.banner.title", "NEW TITLE UNLOCKED!") : _text.T("honor.banner.frame", "NEW FRAME UNLOCKED!"),
                    d.Name + "  -  " + CosmeticCatalog.RarityName(d.Rarity), d.Kind == CosmeticKind.Frame && _art != null ? _art.Frame(d.Id) : _friendsIcon);
            }
        }

        private void HandleSocialEvent(SocialEvent e)
        {
            if (!_ready) return;
            string name = e.Person != null ? e.Person.Name : string.Empty;
            if (e.Kind == SocialEventKind.RequestReceived)
            {
                if (_centerPresenter.ShowsReceivedRequests) return; // already looking at it
                Banner(_text.T("social.banner.request", "NEW FRIEND REQUEST!"), _text.F("social.banner.request.text", "{0} wants to be your friend", name), _friendsIcon);
            }
            else
            {
                Banner(_text.T("social.banner.friend", "NEW FRIEND!"), _text.F("social.toast.friends", "You and {0} are now friends!", name), _friendsIcon);
            }
        }

        private void Toast(string message, bool success)
        {
            if (string.IsNullOrEmpty(message)) return;
            if (_centerPresenter.IsOpen && _center.IsOpen && !_profilePresenter.IsOpen && !_privacyPresenter.IsOpen)
            {
                _center.ShowMessage(message, success); // in the window: a banner would cover its header and close button
                return;
            }

            Banner(success ? _text.T("social.banner.title", "FRIENDS") : _text.T("social.banner.problem", "FRIENDS"), message, success || _errorIcon == null ? _friendsIcon : _errorIcon);
        }

        private void Banner(string headline, string text, Sprite icon) =>
            _banner?.Invoke(new GalacticNotification(NotificationKind.Social, null, headline, text, icon, NotificationQueue.DefaultPriority(NotificationKind.Social)));

        private void HandleProfileCopy()
        {
            string code = _social.Profiles.FriendCode;
            if (code != null) Toast(FriendsCenterPresenter.CopyCode(code) ? _text.T("social.toast.copied", "Friend Code copied.") : _text.T("social.toast.copyfail", "The code could not be copied."), true);
        }

        private void HandleEditProfile()
        {
            _profilePresenter.Close();
            _centerPresenter.Close();
            EditProfileRequested?.Invoke();
        }

        private void HandleEditName()
        {
            _privacyPresenter.Close();
            _profilePresenter.Close();
            _centerPresenter.Close();
            EditNameRequested?.Invoke();
        }

        private void ApplyMotion(AlienDefense.Save.GameSettings s)
        {
            _center.SetReducedMotion(s.ReducedMotion);
            _profile.SetReducedMotion(s.ReducedMotion);
            _privacy.SetReducedMotion(s.ReducedMotion);
            _dialog.SetReducedMotion(s.ReducedMotion);
            if (_honor != null) _honor.SetReducedMotion(s.ReducedMotion);
        }
    }
}
