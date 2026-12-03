using System;
using AlienDefense.UI.MainMenu;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Social
{
    /// <summary>The social pieces of the existing Player Profile screen: Friend Code pill (tap = copy), Friends tile with the
    /// request badge in the bottom bar. Hidden where Social is not enabled.</summary>
    public sealed class ProfileSocialView : MonoBehaviour
    {
        [SerializeField] private GameObject[] _roots = Array.Empty<GameObject>();
        [SerializeField] private Button _codeButton;
        [SerializeField] private TMP_Text _code;
        [SerializeField] private Button _friends;
        [SerializeField] private TMP_Text _friendsLabel;
        [SerializeField] private NotificationBadgeView _badge;

        public event Action CopyClicked;
        public event Action FriendsClicked;

        private void Awake()
        {
            if (_codeButton != null) _codeButton.onClick.AddListener(() => CopyClicked?.Invoke());
            if (_friends != null) _friends.onClick.AddListener(() => FriendsClicked?.Invoke());
        }

        public void SetVisible(bool visible)
        {
            foreach (GameObject g in _roots)
            {
                if (g != null) g.SetActive(visible);
            }
        }

        public void Set(string code, bool hasCode, string friendsLabel, int? requests)
        {
            if (_code != null) _code.text = code;
            if (_codeButton != null) _codeButton.interactable = hasCode;
            if (_friendsLabel != null) _friendsLabel.text = friendsLabel;
            if (_badge == null) return;
            if (requests.HasValue && requests.Value > 0) _badge.ShowCount(requests.Value);
            else _badge.Hide();
        }
    }
}
