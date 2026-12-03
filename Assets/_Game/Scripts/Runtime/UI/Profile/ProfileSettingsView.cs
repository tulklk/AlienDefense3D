using System;
using AlienDefense.Save;
using AlienDefense.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Profile
{
    /// <summary>The Settings page of the Profile screen. One source of truth: everything goes through the existing
    /// SettingsService (saved in the profile save's Settings block; AudioService and the tractor-beam vibration read
    /// it), the language code through PlayerProfileService. Sound = SFX volume, Music = music volume - never master.
    ///
    /// Sub-pages are one shared ProfileInfoPopupView: Language (saved choice; the game text is English only for
    /// now), Account (local save only - shows the real Player ID with Copy; no fake cloud/login), Other (graphics
    /// quality, frame rate and camera shake - all real SettingsService settings). Contact Us / Privacy Policy use
    /// ProfileSettingsConfig and stay greyed out while their address is empty.</summary>
    public sealed class ProfileSettingsView : MonoBehaviour
    {
        [SerializeField] private SettingsToggleRow _soundRow;
        [SerializeField] private SettingsToggleRow _musicRow;
        [SerializeField] private SettingsToggleRow _vibrationRow;
        [SerializeField] private SettingsLargeButton _languageButton;
        [SerializeField] private SettingsLargeButton _accountButton;
        [SerializeField] private SettingsLargeButton _otherButton;
        [SerializeField] private SettingsLargeButton _contactButton;
        [SerializeField] private Button _privacyButton;
        [SerializeField] private CanvasGroup _privacyGroup;
        [SerializeField] private TMP_Text _versionText;
        [SerializeField] private ProfileInfoPopupView _popup;
        [SerializeField] private ProfileSettingsConfig _config;

        private SettingsService _settings;
        private PlayerProfileService _profile;
        private bool _wired;

        /// <summary>Toasts go through the Profile screen's toast.</summary>
        public event Action<string> ToastRequested;

        public void Configure(SettingsToggleRow sound, SettingsToggleRow music, SettingsToggleRow vibration,
            SettingsLargeButton language, SettingsLargeButton account, SettingsLargeButton other, SettingsLargeButton contact,
            Button privacy, CanvasGroup privacyGroup, TMP_Text version, ProfileInfoPopupView popup, ProfileSettingsConfig config)
        {
            _soundRow = sound;
            _musicRow = music;
            _vibrationRow = vibration;
            _languageButton = language;
            _accountButton = account;
            _otherButton = other;
            _contactButton = contact;
            _privacyButton = privacy;
            _privacyGroup = privacyGroup;
            _versionText = version;
            _popup = popup;
            _config = config;
        }

        public void Bind(SettingsService settings, PlayerProfileService profile)
        {
            _settings = settings;
            _profile = profile;
            Wire();
        }

        private void Wire()
        {
            if (_wired)
            {
                return;
            }

            _wired = true;
            if (_soundRow != null) _soundRow.Clicked += ToggleSound;
            if (_musicRow != null) _musicRow.Clicked += ToggleMusic;
            if (_vibrationRow != null) _vibrationRow.Clicked += ToggleVibration;
            if (_languageButton != null) _languageButton.Clicked += OpenLanguage;
            if (_accountButton != null) _accountButton.Clicked += OpenAccount;
            if (_otherButton != null) _otherButton.Clicked += OpenOther;
            if (_contactButton != null) _contactButton.Clicked += OpenContact;
            _privacyButton?.onClick.AddListener(OpenPrivacy);
        }

        private void OnDestroy()
        {
            if (!_wired)
            {
                return;
            }

            if (_soundRow != null) _soundRow.Clicked -= ToggleSound;
            if (_musicRow != null) _musicRow.Clicked -= ToggleMusic;
            if (_vibrationRow != null) _vibrationRow.Clicked -= ToggleVibration;
            if (_languageButton != null) _languageButton.Clicked -= OpenLanguage;
            if (_accountButton != null) _accountButton.Clicked -= OpenAccount;
            if (_otherButton != null) _otherButton.Clicked -= OpenOther;
            if (_contactButton != null) _contactButton.Clicked -= OpenContact;
            _privacyButton?.onClick.RemoveListener(OpenPrivacy);
        }

        /// <summary>Re-reads every value (on open; there is nothing to poll).</summary>
        public void Refresh()
        {
            GameSettings current = _settings != null ? _settings.Current : default;
            bool hasSettings = _settings != null;
            _soundRow?.SetOn(!hasSettings || current.SfxVolume > 0f, false);
            _musicRow?.SetOn(!hasSettings || current.MusicVolume > 0f, false);
            _vibrationRow?.SetOn(!hasSettings || current.HapticsEnabled, false);

            string code = _profile != null ? _profile.LanguageCode : "en";
            _languageButton?.SetLabel(_config != null ? _config.DisplayNameOf(code) : "English");

            bool hasEmail = _config != null && !string.IsNullOrEmpty(_config.SupportEmail);
            bool hasPrivacy = _config != null && !string.IsNullOrEmpty(_config.PrivacyPolicyUrl);
            _contactButton?.SetAvailable(hasEmail);
            if (_privacyButton != null) _privacyButton.interactable = hasPrivacy;
            if (_privacyGroup != null) _privacyGroup.alpha = hasPrivacy ? 1f : 0.45f;

            if (_versionText != null)
            {
                _versionText.text = "v " + Application.version;
            }

            _popup?.Hide();
        }

        public void HidePopup()
        {
            _popup?.Hide();
        }

        // ------------------------------------------------------------------ toggles

        private void ToggleSound()
        {
            if (_settings == null) return;
            bool on = _settings.Current.SfxVolume > 0f;
            _settings.SetSfxVolume(on ? 0f : (_config != null ? _config.SoundOnVolume : 0.8f));
            _soundRow?.SetOn(!on, true);
        }

        private void ToggleMusic()
        {
            if (_settings == null) return;
            bool on = _settings.Current.MusicVolume > 0f;
            _settings.SetMusicVolume(on ? 0f : (_config != null ? _config.MusicOnVolume : 0.6f));
            _musicRow?.SetOn(!on, true);
        }

        private void ToggleVibration()
        {
            if (_settings == null) return;
            bool on = !_settings.Current.HapticsEnabled;
            _settings.SetHapticsEnabled(on);
            _vibrationRow?.SetOn(on, true);
            if (on)
            {
#if UNITY_ANDROID || UNITY_IOS
                Handheld.Vibrate(); // a short buzz confirms it
#endif
            }
        }

        // ------------------------------------------------------------------ sub-pages

        private void OpenLanguage()
        {
            if (_popup == null || _config == null) return;
            ProfileSettingsConfig.Language[] languages = _config.Languages;
            int count = Mathf.Min(3, languages.Length);
            var labels = new string[count];
            var actions = new Action[count];
            string current = _profile != null ? _profile.LanguageCode : "en";
            int selected = -1;
            for (int i = 0; i < count; i++)
            {
                ProfileSettingsConfig.Language language = languages[i];
                labels[i] = language.DisplayName;
                if (language.Code == current) selected = i;
                int index = i;
                actions[i] = () =>
                {
                    _profile?.SetLanguageCode(language.Code);
                    _popup.SetSelected(index);
                    _languageButton?.SetLabel(language.DisplayName);
                };
            }

            _popup.Show("Language", "Game text is in English for now.", labels, actions, selected);
        }

        /// <summary>Set by MainMenuPresenter to open the Account Center (Unity Authentication status). Without it the
        /// button falls back to the plain local-save popup below.</summary>
        public Action AccountHandler { get; set; }

        /// <summary>Unity Authentication Player ID of the signed-in account (null while signed out). Set by the profile presenter.</summary>
        public Func<string> PlayerIdSource { get; set; }

        private void OpenAccount()
        {
            if (AccountHandler != null)
            {
                AccountHandler();
                return;
            }

            if (_popup == null) return;
            string id = PlayerIdSource?.Invoke();
            if (string.IsNullOrEmpty(id)) id = "Not signed in";
            _popup.Show("Account",
                "Player ID\n<b>" + id + "</b>\n\nProgress is saved on this device. Cloud save is not connected yet.",
                new[] { "Copy ID" },
                new Action[] { CopyId });
        }

        private void CopyId()
        {
            string id = PlayerIdSource?.Invoke();
            if (string.IsNullOrEmpty(id))
            {
                ToastRequested?.Invoke("Sign in to get your Player ID.");
                return;
            }

            GUIUtility.systemCopyBuffer = id;
            ToastRequested?.Invoke("Player ID copied!");
        }

        private void OpenOther()
        {
            if (_popup == null || _settings == null) return;
            _popup.Show("Other", null,
                new[] { QualityLabel(), FrameRateLabel(), ShakeLabel(), MotionLabel() },
                new Action[] { CycleQuality, ToggleFrameRate, ToggleShake, ToggleMotion });
        }

        private string QualityLabel()
        {
            string[] names = QualitySettings.names;
            int level = _settings.Current.QualityLevel;
            string name = level >= 0 && level < names.Length ? names[level] : level.ToString();
            return "Graphics: " + name;
        }

        private string FrameRateLabel() => "Frame rate: " + _settings.Current.TargetFrameRate + " FPS";

        private string ShakeLabel() => "Camera shake: " + (_settings.Current.CameraShakeEnabled ? "On" : "Off");

        private void CycleQuality()
        {
            int count = Mathf.Max(1, QualitySettings.names.Length);
            _settings.SetQualityLevel((_settings.Current.QualityLevel + 1) % count);
            _popup.SetOptionLabel(0, QualityLabel());
        }

        private void ToggleFrameRate()
        {
            _settings.SetTargetFrameRate(_settings.Current.TargetFrameRate == 60 ? 30 : 60);
            _popup.SetOptionLabel(1, FrameRateLabel());
        }

        private string MotionLabel() => "Reduced motion: " + (_settings.Current.ReducedMotion ? "On" : "Off");

        private void ToggleMotion()
        {
            _settings.SetReducedMotion(!_settings.Current.ReducedMotion);
            _popup.SetOptionLabel(3, MotionLabel());
        }

        private void ToggleShake()
        {
            _settings.SetCameraShakeEnabled(!_settings.Current.CameraShakeEnabled);
            _popup.SetOptionLabel(2, ShakeLabel());
        }

        private void OpenContact()
        {
            if (_config == null || string.IsNullOrEmpty(_config.SupportEmail)) return;
            string subject = Uri.EscapeDataString("Alien Defense 3D support - " + (_profile != null ? _profile.ProfileId : ""));
            Application.OpenURL("mailto:" + _config.SupportEmail + "?subject=" + subject);
        }

        private void OpenPrivacy()
        {
            if (_config == null || string.IsNullOrEmpty(_config.PrivacyPolicyUrl)) return;
            Application.OpenURL(_config.PrivacyPolicyUrl);
        }
    }
}
