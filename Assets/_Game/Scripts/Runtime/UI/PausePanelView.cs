using System;
using System.Collections.Generic;
using AlienDefense.Progression;
using AlienDefense.Data;
using AlienDefense.Economy;
using AlienDefense.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI
{
    /// <summary>The pause screen: audio/haptics toggles, this match's damage leaders, the skills picked so far, and
    /// the Continue / Leave / close buttons. A view only - it reads the services it is bound to and raises events;
    /// resuming and leaving the level stay with GameStateUIController.
    ///
    /// Everything is refreshed in OnEnable, because the panel is only shown while the game is paused - nothing here
    /// needs to tick.</summary>
    public sealed class PausePanelView : MonoBehaviour
    {
        /// <summary>One "abilities and effects" slot: an empty frame until the player picks that skill.</summary>
        [Serializable]
        public struct AbilitySlot
        {
            public GameObject Root;
            public Image Icon;
            public TMP_Text RankText;

            [Tooltip("Optional. Highlight frame, shown on active abilities (the auto-firing Missile).")]
            public GameObject Selected;
        }

        /// <summary>A round on/off button; the dimmed icon is the "off" state.</summary>
        [Serializable]
        public struct SettingToggle
        {
            public Button Button;
            public Image Icon;
            [Tooltip("Optional. Shown while the setting is off (e.g. a slash overlay).")]
            public GameObject OffOverlay;
        }

        private const float MutedVolume = 0f;
        private static readonly Color OnTint = Color.white;
        private static readonly Color OffTint = new Color(0.45f, 0.45f, 0.5f, 1f);

        [Header("Buttons")]
        [SerializeField]
        private Button _continueButton;

        [SerializeField]
        [Tooltip("Optional. Same as Continue - the X in the panel's corner.")]
        private Button _closeButton;

        [SerializeField]
        [Tooltip("Optional. Leaves the level; GameStateUIController decides where to.")]
        private Button _leaveButton;

        [SerializeField]
        [Tooltip("Optional. Kept for levels that still offer a restart button.")]
        private Button _restartButton;

        [Header("Header")]
        [SerializeField]
        [Tooltip("Optional.")]
        private TMP_Text _titleText;

        [SerializeField]
        [Tooltip("Optional. The line under the title, e.g. Perfect Clear while the base is untouched.")]
        private TMP_Text _subtitleText;

        [Header("Damage leaders")]
        [SerializeField]
        [Tooltip("The gold / silver / bronze podium; it owns the \"No statistics yet\" label.")]
        private DamageLeadersView _leaders;

        [SerializeField]
        [Tooltip("Optional. The small green chart button beside DAMAGE LEADERS.")]
        private Button _statisticsButton;

        [SerializeField]
        [Tooltip("Optional. The level's shared Damage Statistics popup.")]
        private DamageStatisticsPopupView _statisticsPopup;

        [Header("Abilities and effects")]
        [SerializeField]
        private AbilitySlot[] _abilitySlots = new AbilitySlot[0];

        [Header("Settings")]
        [SerializeField]
        private SettingToggle _sfxToggle;

        [SerializeField]
        private SettingToggle _musicToggle;

        [SerializeField]
        private SettingToggle _vibrationToggle;

        [SerializeField, Range(0f, 1f)]
        [Tooltip("Volume restored when the player switches a muted channel back on.")]
        private float _defaultSfxVolume = 0.8f;

        [SerializeField, Range(0f, 1f)]
        private float _defaultMusicVolume = 0.6f;

        public event Action ResumeClicked;
        public event Action RestartClicked;
        public event Action MainMenuClicked;

        private SettingsService _settings;
        private PlayerSkillService _skills;
        private BattleDamageReport _damage;
        private readonly List<SkillType> _skillOrder = new List<SkillType>();
        private List<DamageResultEntry> _entries = new List<DamageResultEntry>();

        private bool _listenersWired;

        private void Awake()
        {
            WireListeners();
        }

        /// <summary>Hooking the buttons is done once, from whichever comes first: Awake in a running scene, or Bind
        /// (which is also how an editor-mode test can exercise the panel without a scene).</summary>
        private void WireListeners()
        {
            if (_listenersWired)
            {
                return;
            }

            _listenersWired = true;
            AddListener(_continueButton, HandleResumeClicked);
            AddListener(_closeButton, HandleResumeClicked);
            AddListener(_leaveButton, HandleMainMenuClicked);
            AddListener(_restartButton, HandleRestartClicked);
            AddListener(_sfxToggle.Button, HandleSfxToggled);
            AddListener(_musicToggle.Button, HandleMusicToggled);
            AddListener(_vibrationToggle.Button, HandleVibrationToggled);
            AddListener(_statisticsButton, HandleStatisticsClicked);
        }

        /// <summary>Wires the level's services. All optional: without them the panel still opens, with empty stats
        /// and toggles that do nothing.</summary>
        public void Bind(SettingsService settings, PlayerSkillService skills, BattleDamageReport damage)
        {
            WireListeners();
            _settings = settings;
            _skills = skills;
            _damage = damage;

            if (isActiveAndEnabled)
            {
                Refresh();
            }
        }

        private void OnEnable()
        {
            Refresh();
        }

        /// <summary>The pause screen closing (Continue, X, Leave, back button) takes the statistics popup with it.</summary>
        private void OnDisable()
        {
            if (_statisticsPopup != null && _statisticsPopup.IsOpen)
            {
                _statisticsPopup.HideImmediate();
            }
        }

        /// <summary>Re-reads the services into the panel. Safe to call at any time.</summary>
        public void Refresh()
        {
            RefreshToggles();
            RefreshDamageLeaders();
            RefreshAbilities();
        }

        public void SetTitle(string text)
        {
            if (_titleText != null)
            {
                _titleText.text = text;
            }
        }

        /// <summary>Optional line under the title, e.g. "Perfect Clear" while the base has taken no damage.</summary>
        public void SetSubtitle(string text)
        {
            if (_subtitleText != null)
            {
                _subtitleText.text = text;
                _subtitleText.gameObject.SetActive(!string.IsNullOrEmpty(text));
            }
        }

        /// <summary>Top three of the live totals on the podium; "No statistics yet" before anything has been hit.</summary>
        private void RefreshDamageLeaders()
        {
            _entries = _damage != null ? _damage.Snapshot() : new List<DamageResultEntry>();
            if (_leaders != null)
            {
                _leaders.Show(_entries);
            }
        }

        /// <summary>The full list in the shared popup, drawn over this panel; closing it comes back here.</summary>
        private void HandleStatisticsClicked()
        {
            if (_statisticsPopup == null)
            {
                return;
            }

            _entries = _damage != null ? _damage.Snapshot() : new List<DamageResultEntry>();
            _statisticsPopup.Open(_entries, _damage != null ? _damage.TotalDamage : 0f);
        }

        private void RefreshAbilities()
        {
            _skillOrder.Clear();
            if (_skills != null)
            {
                foreach (SkillType type in (SkillType[])Enum.GetValues(typeof(SkillType)))
                {
                    if (_skills.GetRank(type) > 0)
                    {
                        _skillOrder.Add(type);
                    }
                }
            }

            for (int i = 0; i < _abilitySlots.Length; i++)
            {
                AbilitySlot slot = _abilitySlots[i];
                bool used = i < _skillOrder.Count;
                SkillDefinition definition = used ? _skills.GetDefinition(_skillOrder[i]) : null;

                if (slot.Icon != null)
                {
                    slot.Icon.sprite = definition != null ? definition.Icon : null;
                    slot.Icon.enabled = definition != null && definition.Icon != null;
                }

                if (slot.RankText != null)
                {
                    int rank = used ? _skills.GetRank(_skillOrder[i]) : 0;
                    slot.RankText.text = rank > 0 ? "x" + rank : string.Empty;
                    slot.RankText.gameObject.SetActive(rank > 0);
                }

                if (slot.Selected != null)
                {
                    // Missile is the one active ability (it fires on its own); the others are passive boosts.
                    slot.Selected.SetActive(used && _skillOrder[i] == SkillType.Missile);
                }
            }
        }

        private void RefreshToggles()
        {
            if (_settings == null)
            {
                ApplyToggleVisual(_sfxToggle, true);
                ApplyToggleVisual(_musicToggle, true);
                ApplyToggleVisual(_vibrationToggle, true);
                return;
            }

            ApplyToggleVisual(_sfxToggle, _settings.Current.SfxVolume > 0f);
            ApplyToggleVisual(_musicToggle, _settings.Current.MusicVolume > 0f);
            ApplyToggleVisual(_vibrationToggle, _settings.Current.HapticsEnabled);
        }

        private static void ApplyToggleVisual(SettingToggle toggle, bool isOn)
        {
            if (toggle.Icon != null)
            {
                toggle.Icon.color = isOn ? OnTint : OffTint;
            }

            if (toggle.OffOverlay != null)
            {
                toggle.OffOverlay.SetActive(!isOn);
            }
        }

        private void HandleSfxToggled()
        {
            if (_settings == null)
            {
                return;
            }

            bool isOn = _settings.Current.SfxVolume > 0f;
            _settings.SetSfxVolume(isOn ? MutedVolume : _defaultSfxVolume);
            ApplyToggleVisual(_sfxToggle, !isOn);
        }

        private void HandleMusicToggled()
        {
            if (_settings == null)
            {
                return;
            }

            bool isOn = _settings.Current.MusicVolume > 0f;
            _settings.SetMusicVolume(isOn ? MutedVolume : _defaultMusicVolume);
            ApplyToggleVisual(_musicToggle, !isOn);
        }

        private void HandleVibrationToggled()
        {
            if (_settings == null)
            {
                return;
            }

            bool isOn = _settings.Current.HapticsEnabled;
            _settings.SetHapticsEnabled(!isOn);
            ApplyToggleVisual(_vibrationToggle, !isOn);
        }

        private void HandleResumeClicked()
        {
            ResumeClicked?.Invoke();
        }

        private void HandleRestartClicked()
        {
            RestartClicked?.Invoke();
        }

        private void HandleMainMenuClicked()
        {
            MainMenuClicked?.Invoke();
        }

        private void OnDestroy()
        {
            RemoveListener(_continueButton, HandleResumeClicked);
            RemoveListener(_closeButton, HandleResumeClicked);
            RemoveListener(_leaveButton, HandleMainMenuClicked);
            RemoveListener(_restartButton, HandleRestartClicked);
            RemoveListener(_sfxToggle.Button, HandleSfxToggled);
            RemoveListener(_musicToggle.Button, HandleMusicToggled);
            RemoveListener(_vibrationToggle.Button, HandleVibrationToggled);
            RemoveListener(_statisticsButton, HandleStatisticsClicked);
        }

        private static void AddListener(Button button, UnityEngine.Events.UnityAction action)
        {
            if (button != null)
            {
                button.onClick.AddListener(action);
            }
        }

        private static void RemoveListener(Button button, UnityEngine.Events.UnityAction action)
        {
            if (button != null)
            {
                button.onClick.RemoveListener(action);
            }
        }
    }
}
