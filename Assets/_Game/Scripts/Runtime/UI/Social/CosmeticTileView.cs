using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Social
{
    /// <summary>One cell of the Edit Profile collection grid. Artwork, rarity strip, lock overlay, price tag, ANIMATED badge, selection ring
    /// and EQUIPPED badge are separate layers - nothing is baked into the art. Selecting never equips or buys.</summary>
    public sealed class CosmeticTileView : MonoBehaviour
    {
        [SerializeField] private Button _button;
        [SerializeField] private CosmeticAvatarView _display;
        [SerializeField] private Image _rarity;
        [SerializeField] private GameObject _locked;
        [SerializeField] private GameObject _selected;
        [SerializeField] private GameObject _equipped;
        [SerializeField] private TextMeshProUGUI _equippedLabel;
        [SerializeField] private GameObject _priceRoot;
        [SerializeField] private Image _priceIcon;
        [SerializeField] private TextMeshProUGUI _priceText;
        [SerializeField] private GameObject _animated;

        [Header("State indicators V2.1 (optional)")]
        [Tooltip("Gold ring of the equipped item; replaces the selection ring on that tile (one border at a time).")]
        [SerializeField] private GameObject _equippedRing;
        [Tooltip("Corner check of an owned item that is not equipped (same corner as the padlock of a locked item).")]
        [SerializeField] private GameObject _ownedMark;
        [Tooltip("PREVIEW chip on a selected owned item that is not equipped (same slot as the price / EQUIPPED chip).")]
        [SerializeField] private GameObject _previewTag;

        private int _index;
        public event Action<int> Clicked;

        private void Awake()
        {
            if (_button != null) _button.onClick.AddListener(() => Clicked?.Invoke(_index));
        }

        /// <summary>Live animation of the tile art (Light tier: only the light layers, max 4 particles each). Non-animated ids stop.</summary>
        public void SetEffects(CosmeticFxLibrary library, string avatarId, string frameId, bool reducedMotion)
        {
            if (_display == null) return;
            _display.EnsureFx(library, CosmeticFxPlayer.Tier.Light);
            if (_display.Fx == null) return;
            _display.Fx.SetReducedMotion(reducedMotion);
            _display.SetEffects(avatarId, frameId);
        }

        public void SetReducedMotion(bool reduced)
        {
            if (_display != null && _display.Fx != null) _display.Fx.SetReducedMotion(reduced);
        }

        public void Bind(int index, Sprite portrait, Sprite frame, Color rarity, bool owned, bool equipped, bool selected, string equippedText,
            Sprite priceIcon = null, string priceText = null, bool animated = false)
        {
            _index = index;
            _display?.Set(portrait, frame);
            _display?.SetDimmed(!owned);
            if (_rarity != null) _rarity.color = rarity;
            if (_locked != null) _locked.SetActive(!owned);
            // one border, one corner mark and one bottom chip per tile, so nothing stacks:
            // border  = gold (equipped) | cyan (selected) ; corner = padlock (locked) | check (owned, not equipped)
            // bottom  = price (locked) | EQUIPPED | PREVIEW (selected owned item)
            bool rings = _equippedRing != null;
            if (_selected != null) _selected.SetActive(selected && !(rings && equipped));
            if (_equippedRing != null) _equippedRing.SetActive(equipped);
            if (_ownedMark != null) _ownedMark.SetActive(owned && !equipped);
            if (_previewTag != null) _previewTag.SetActive(selected && owned && !equipped);
            if (_equipped != null) _equipped.SetActive(equipped);
            if (_equippedLabel != null) _equippedLabel.text = equippedText;
            bool price = !owned && priceIcon != null && !string.IsNullOrEmpty(priceText);
            if (_priceRoot != null) _priceRoot.SetActive(price);
            if (price)
            {
                if (_priceIcon != null) _priceIcon.sprite = priceIcon;
                if (_priceText != null) _priceText.text = priceText;
            }

            if (_animated != null) _animated.SetActive(animated);
        }
    }
}
