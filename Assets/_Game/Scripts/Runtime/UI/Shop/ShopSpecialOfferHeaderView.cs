using System;
using System.Collections.Generic;
using AlienDefense.Shop;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Shop
{
    /// <summary>The Special Offers banner (user reference 2026-11-30): offer-cycle countdown chip, "i" info panel,
    /// free daily gift box (top right), "Tap to change the Tower" bubble + green change button that switches the
    /// tower card the offers pay, a hologram of the picked tower on the banner screen, and the offer panel's footer
    /// (kept below the runtime-built tier cards). Display + input only: ShopService owns the rules, the presenter
    /// supplies the tower choices and shows the reward popup.</summary>
    public sealed class ShopSpecialOfferHeaderView : MonoBehaviour
    {
        /// <summary>One "Tap to change the Tower" option (the Base or an owned tower).</summary>
        public struct TowerChoice
        {
            public string CardId;
            public string Name;
            public Sprite Icon;
            public bool IsBase;
        }

        [Header("Countdown + info")]
        [SerializeField, Tooltip("Real time left of the offer cycle (purchase limits refresh when it ends).")]
        private TMP_Text _timerText;

        [SerializeField]
        private Button _infoButton;

        [SerializeField]
        private GameObject _infoPanel;

        [SerializeField]
        private Button _infoCloseButton;

        [SerializeField]
        private TMP_Text _infoText;

        [Header("Daily gift box")]
        [SerializeField]
        private Button _giftButton;

        [SerializeField]
        private RectTransform _giftIcon;

        [SerializeField]
        private GameObject _giftBadge;

        [SerializeField, Tooltip("\"FREE\" while a gift waits, else the time until the next one.")]
        private TMP_Text _giftLabel;

        [Header("Tower choice")]
        [SerializeField]
        private Button _changeButton;

        [SerializeField]
        private RectTransform _changeIcon;

        [SerializeField, Tooltip("Hologram on the banner screen (hidden for the Base: the art already shows it).")]
        private GameObject _hologram;

        [SerializeField]
        private Image _hologramIcon;

        [SerializeField]
        private TMP_Text _towerName;

        [Header("Offer panel")]
        [SerializeField, Tooltip("Bottom edge of the panel around the tiers; moved below the runtime cards.")]
        private RectTransform _panelFooter;

        private readonly List<TowerChoice> _choices = new List<TowerChoice>();
        private ShopService _service;
        private Func<List<TowerChoice>, int> _collectChoices;
        private Action _onGiftClaimed;
        private Action _onTowerChanged;
        private Tween _giftIdle;
        private bool _wired;

        /// <param name="collectChoices">Fills the list with the Base + the towers the player owns.</param>
        /// <param name="onGiftClaimed">Called when a waiting gift box opens: the presenter claims it through ShopService
        /// and shows the reward popup.</param>
        /// <param name="onTowerChanged">Called after the pick changed (the presenter re-binds the offer cards).</param>
        public void Bind(ShopService service, Func<List<TowerChoice>, int> collectChoices, Action onGiftClaimed, Action onTowerChanged)
        {
            _service = service;
            _collectChoices = collectChoices;
            _onGiftClaimed = onGiftClaimed;
            _onTowerChanged = onTowerChanged;
            if (!_wired)
            {
                _wired = true;
                _infoButton?.onClick.AddListener(() => ShowInfo(true));
                _infoCloseButton?.onClick.AddListener(() => ShowInfo(false));
                _giftButton?.onClick.AddListener(HandleGift);
                _changeButton?.onClick.AddListener(HandleChange);
            }

            ShowInfo(false);
            if (_infoText != null && service?.Catalog != null)
            {
                _infoText.text =
                    "<b>Base Special Pack</b>\n\n" +
                    "- Each tier can be bought once per offer cycle. The timer shows when the cycle (" +
                    service.Catalog.OfferCycleHours / 24 + " days) refreshes.\n" +
                    "- Tap the green button to choose which tower's cards the packs give (your Base or a tower you own).\n" +
                    "- \"% Value\" compares a pack with the Crystals the same money buys at the best Crystals price.\n" +
                    "- The gift box gives " + service.Catalog.SpecialGiftGems + " free Gems once a day.";
            }

            Refresh(DateTime.UtcNow);
        }

        public void Refresh(DateTime nowUtc)
        {
            if (_service == null)
            {
                return;
            }

            RefreshTower();
            KeepFooterLast();
            Tick(nowUtc);
        }

        /// <summary>Once per second while the tab is shown.</summary>
        public void Tick(DateTime nowUtc)
        {
            if (_service == null)
            {
                return;
            }

            if (_timerText != null)
            {
                _timerText.text = ShopFormat.Countdown(_service.GetOfferTimeLeft(nowUtc));
            }

            DateTime local = nowUtc.ToLocalTime();
            bool gift = _service.CanClaimSpecialGift(local);
            if (_giftBadge != null)
            {
                _giftBadge.SetActive(gift);
            }

            if (_giftLabel != null)
            {
                _giftLabel.text = gift ? "FREE" : ShopFormat.Countdown(_service.GetSpecialGiftTimeLeft(local));
            }

            SetGiftIdle(gift);
        }

        /// <summary>The footer is a static child; the tier cards are appended at runtime, so it moves back last.</summary>
        public void KeepFooterLast()
        {
            if (_panelFooter != null)
            {
                _panelFooter.SetAsLastSibling();
            }
        }

        private void ShowInfo(bool show)
        {
            if (_infoPanel != null)
            {
                _infoPanel.SetActive(show);
            }
        }

        private void HandleGift()
        {
            if (_service == null || _giftIcon == null)
            {
                return;
            }

            _giftIcon.DOKill(true);
            if (_onGiftClaimed != null && _service.CanClaimSpecialGift(DateTime.Now))
            {
                _giftIcon.localScale = Vector3.one;
                _giftIcon.DOPunchScale(Vector3.one * 0.35f, 0.45f, 6, 0.6f).SetUpdate(true).SetLink(gameObject)
                    .OnComplete(() => _onGiftClaimed?.Invoke());
                return;
            }

            // already opened today: a small shake, the label shows when the next gift arrives
            _giftIcon.DOShakeRotation(0.4f, new Vector3(0f, 0f, 14f), 18, 90f).SetUpdate(true).SetLink(gameObject);
        }

        private void HandleChange()
        {
            if (_service == null || _collectChoices == null)
            {
                return;
            }

            _choices.Clear();
            _collectChoices(_choices);
            Spin(); // the only animation: one turn around the button's own centre
            if (_choices.Count <= 1)
            {
                return; // nothing else owned yet
            }

            int current = IndexOf(_service.SpecialOfferCardId);
            TowerChoice next = _choices[(current + 1) % _choices.Count];
            _service.SetSpecialOfferCard(next.CardId);
            RefreshTower();
            _onTowerChanged?.Invoke();
        }

        private void RefreshTower()
        {
            _choices.Clear();
            _collectChoices?.Invoke(_choices);
            int index = IndexOf(_service.SpecialOfferCardId);
            if (index < 0)
            {
                // the stored pick is no longer owned (or the save is new): fall back to the Base card
                _service.SetSpecialOfferCard(null);
                index = IndexOf(_service.SpecialOfferCardId);
            }

            TowerChoice choice = index >= 0 ? _choices[index] : default;
            if (_towerName != null)
            {
                _towerName.text = string.IsNullOrEmpty(choice.Name) ? "UFO Base" : choice.Name;
            }

            bool holo = index >= 0 && !choice.IsBase && choice.Icon != null;
            if (_hologram != null)
            {
                _hologram.SetActive(holo);
            }

            if (holo && _hologramIcon != null)
            {
                _hologramIcon.sprite = choice.Icon;
                _hologramIcon.preserveAspect = true;
            }
        }

        private int IndexOf(string cardId)
        {
            for (int i = 0; i < _choices.Count; i++)
            {
                if (_choices[i].CardId == cardId)
                {
                    return i;
                }
            }

            return -1;
        }

        private void SetGiftIdle(bool waiting)
        {
            if (_giftIcon == null)
            {
                return;
            }

            if (waiting && (_giftIdle == null || !_giftIdle.IsActive()))
            {
                _giftIdle = _giftIcon.DOScale(1.08f, 0.6f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo)
                    .SetUpdate(true).SetLink(gameObject);
            }
            else if (!waiting && _giftIdle != null && _giftIdle.IsActive())
            {
                _giftIdle.Kill();
                _giftIdle = null;
                _giftIcon.localScale = Vector3.one;
            }
        }

        private void Spin()
        {
            if (_changeIcon == null)
            {
                return;
            }

            _changeIcon.DOKill(true);
            _changeIcon.localEulerAngles = Vector3.zero;
            _changeIcon.DOLocalRotate(new Vector3(0f, 0f, -360f), 0.45f, RotateMode.FastBeyond360)
                .SetEase(Ease.OutCubic).SetUpdate(true).SetLink(gameObject);
        }

        private void OnDisable()
        {
            _giftIdle?.Kill();
            _giftIdle = null;
            if (_giftIcon != null)
            {
                _giftIcon.localScale = Vector3.one;
            }
        }
    }
}
