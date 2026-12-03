using System;
using AlienDefense.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.MainMenu
{
    /// <summary>The ENERGY REFILL panel (TopHUD energy "+"): gold title banner, a status line (current energy and the
    /// next natural point), two offer cards side by side (free-with-ad, Gems) and an optional Friend Gifts link.
    /// Built by AlienDefense/UI Kit/Build Resource Refill Popups. Dumb view: ResourceRefillPresenter fills it.</summary>
    public sealed class EnergyRefillPanelView : MonoBehaviour
    {
        [SerializeField] private MenuModal _modal;
        [SerializeField] private Button _closeButton;
        [SerializeField] private TMP_Text _status;
        [SerializeField] private EnergyRefillCardView _adCard;
        [SerializeField] private EnergyRefillCardView _gemCard;
        [SerializeField] private Button _friendButton;

        private Action _friendAction;

        public event Action Closed;

        public bool IsOpen => gameObject.activeSelf;
        public EnergyRefillCardView AdCard => _adCard;
        public EnergyRefillCardView GemCard => _gemCard;
        public bool FriendLinkShown => _friendButton != null && _friendButton.gameObject.activeSelf;
        public string Status => _status != null ? _status.text : string.Empty;

        private void Awake()
        {
            if (_closeButton != null) _closeButton.onClick.AddListener(Close);
            if (_friendButton != null) _friendButton.onClick.AddListener(HandleFriend);
        }

        public void SetStatus(string status)
        {
            if (_status != null) _status.text = status ?? string.Empty;
        }

        /// <summary>Shows or hides the ad card; with it hidden the Gem card moves to the centre.</summary>
        public void SetAdCardVisible(bool visible)
        {
            if (_adCard != null)
            {
                _adCard.gameObject.SetActive(visible);
                SetX(_adCard, -_cardOffset);
            }

            if (_gemCard != null) SetX(_gemCard, visible ? _cardOffset : 0f);
        }

        [SerializeField, Tooltip("Horizontal distance of each card from the centre when both are shown.")]
        private float _cardOffset = 200f;

        private static void SetX(Component card, float x)
        {
            var rt = (RectTransform)card.transform;
            rt.anchoredPosition = new Vector2(x, rt.anchoredPosition.y);
        }

        /// <summary>Null hides the Friend Gifts link (Social not available).</summary>
        public void SetFriendLink(Action action)
        {
            _friendAction = action;
            if (_friendButton != null) _friendButton.gameObject.SetActive(action != null);
            if (_window != null)
            {
                // no link: the window ends just under the cards instead of leaving an empty strip
                _window.sizeDelta = new Vector2(_window.sizeDelta.x, action != null ? _heightWithLink : _heightWithoutLink);
            }
        }

        [SerializeField, Tooltip("The panel window (its height follows whether the Friend Gifts link is shown).")]
        private RectTransform _window;
        [SerializeField] private float _heightWithLink = 920f;
        [SerializeField] private float _heightWithoutLink = 810f;

        public void PressFriendLink()
        {
            if (FriendLinkShown) HandleFriend();
        }

        private void HandleFriend()
        {
            Action action = _friendAction;
            Close();
            action?.Invoke();
        }

        public void Open()
        {
            if (IsOpen) return; // one popup per tap, never stacked
            if (_modal != null) _modal.RequestOpen();
            else gameObject.SetActive(true);
        }

        public void Close()
        {
            if (!IsOpen) return;
            if (_modal != null) _modal.Close();
            else gameObject.SetActive(false);
            Closed?.Invoke();
        }

        private void OnDestroy()
        {
            if (_closeButton != null) _closeButton.onClick.RemoveListener(Close);
            if (_friendButton != null) _friendButton.onClick.RemoveListener(HandleFriend);
        }
    }
}
