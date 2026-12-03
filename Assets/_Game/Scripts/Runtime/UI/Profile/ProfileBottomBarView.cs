using System;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Profile
{
    /// <summary>Back / Profile / Settings bar of the Profile screen. The selected tab wears the orange tile, the other
    /// the blue one (sprites swap; no runtime tinting of art).</summary>
    public sealed class ProfileBottomBarView : MonoBehaviour
    {
        [SerializeField] private Button _backButton;
        [SerializeField] private Button _profileButton;
        [SerializeField] private Button _settingsButton;
        [SerializeField] private Image _profileTile;
        [SerializeField] private Image _settingsTile;
        [SerializeField] private Sprite _selectedTile;
        [SerializeField] private Sprite _normalTile;

        public event Action BackClicked;
        public event Action ProfileClicked;
        public event Action SettingsClicked;

        public void Wire(Button back, Button profile, Button settings, Image profileTile, Image settingsTile,
            Sprite selectedTile, Sprite normalTile)
        {
            _backButton = back;
            _profileButton = profile;
            _settingsButton = settings;
            _profileTile = profileTile;
            _settingsTile = settingsTile;
            _selectedTile = selectedTile;
            _normalTile = normalTile;
        }

        private void Awake()
        {
            _backButton?.onClick.AddListener(HandleBack);
            _profileButton?.onClick.AddListener(HandleProfile);
            _settingsButton?.onClick.AddListener(HandleSettings);
        }

        private void OnDestroy()
        {
            _backButton?.onClick.RemoveListener(HandleBack);
            _profileButton?.onClick.RemoveListener(HandleProfile);
            _settingsButton?.onClick.RemoveListener(HandleSettings);
        }

        private void HandleBack() => BackClicked?.Invoke();
        private void HandleProfile() => ProfileClicked?.Invoke();
        private void HandleSettings() => SettingsClicked?.Invoke();

        public void SetProfileSelected(bool profileSelected)
        {
            if (_profileTile != null) _profileTile.sprite = profileSelected ? _selectedTile : _normalTile;
            if (_settingsTile != null) _settingsTile.sprite = profileSelected ? _normalTile : _selectedTile;
        }
    }
}
