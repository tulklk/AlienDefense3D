using System;
using AlienDefense.UI.MainMenu;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Defense
{
    /// <summary>One upgrade card of the Defense tab's "Upgrade Cards" grid: the card art (MetaItemDefinition.Icon - the
    /// same sprite the Level Up row and the inventory show) and how many the player owns, as live text (never baked
    /// into the art). Optional tap = open the tower the card upgrades. Dumb view: the presenter passes everything.</summary>
    public sealed class UpgradeCardView : MonoBehaviour
    {
        [SerializeField] private Image _icon;
        [SerializeField] private TMP_Text _quantity;

        [SerializeField]
        [Tooltip("Optional. Tapping the card runs the action the presenter passed (opens the matching tower).")]
        private Button _button;

        private Action _onClick;

        private void Awake()
        {
            if (_button != null)
            {
                _button.onClick.AddListener(HandleClick); // once - reuse by the pool only swaps _onClick
            }
        }

        public void Configure(Sprite icon, int amount)
        {
            Configure(icon, amount, null);
        }

        public void Configure(Sprite icon, int amount, Action onClick)
        {
            _onClick = onClick;
            if (_icon != null)
            {
                _icon.sprite = icon;
                _icon.enabled = icon != null;
            }

            if (_quantity != null)
            {
                _quantity.text = CurrencyFormatter.Format(amount);
            }

            if (_button != null)
            {
                _button.interactable = onClick != null;
            }
        }

        private void HandleClick()
        {
            _onClick?.Invoke();
        }

        private void OnDestroy()
        {
            _button?.onClick.RemoveListener(HandleClick);
        }
    }
}
