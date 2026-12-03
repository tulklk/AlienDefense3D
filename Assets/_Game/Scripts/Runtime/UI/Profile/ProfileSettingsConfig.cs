using System;
using UnityEngine;

namespace AlienDefense.UI.Profile
{
    /// <summary>Developer-filled values for the Settings page (Data/UI/ProfileSettingsConfig.asset). Nothing here is
    /// invented: an empty Support Email / Privacy Policy URL leaves its button greyed out instead of opening a fake
    /// address.</summary>
    [CreateAssetMenu(fileName = "ProfileSettingsConfig", menuName = "AlienDefense/UI/Profile Settings Config")]
    public sealed class ProfileSettingsConfig : ScriptableObject
    {
        [Serializable]
        public struct Language
        {
            [Tooltip("Saved code, e.g. en, vi.")]
            public string Code;
            [Tooltip("Shown on the Language button and in the picker, in that language.")]
            public string DisplayName;
        }

        [Header("Contact / legal (empty = button disabled)")]
        [SerializeField]
        [Tooltip("Opened with mailto: by Contact Us.")]
        private string _supportEmail = "";

        [SerializeField]
        [Tooltip("Opened in the browser by Privacy Policy.")]
        private string _privacyPolicyUrl = "";

        [Header("Language")]
        [SerializeField]
        [Tooltip("Languages offered by the Language button. The game ships English only (2026-11-20); add an entry " +
            "only together with its translated texts.")]
        private Language[] _languages =
        {
            new Language { Code = "en", DisplayName = "English" },
        };

        [Header("Audio toggles")]
        [SerializeField, Range(0.05f, 1f)]
        [Tooltip("SFX volume restored when Sound is switched back on.")]
        private float _soundOnVolume = 0.8f;

        [SerializeField, Range(0.05f, 1f)]
        [Tooltip("Music volume restored when Music is switched back on.")]
        private float _musicOnVolume = 0.6f;

        public string SupportEmail => _supportEmail != null ? _supportEmail.Trim() : "";
        public string PrivacyPolicyUrl => _privacyPolicyUrl != null ? _privacyPolicyUrl.Trim() : "";
        public Language[] Languages => _languages ?? Array.Empty<Language>();
        public float SoundOnVolume => _soundOnVolume;
        public float MusicOnVolume => _musicOnVolume;

        public string DisplayNameOf(string code)
        {
            foreach (Language language in Languages)
            {
                if (language.Code == code)
                {
                    return language.DisplayName;
                }
            }

            return Languages.Length > 0 ? Languages[0].DisplayName : "English";
        }
    }
}
