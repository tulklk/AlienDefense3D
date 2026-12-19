using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Social
{
    /// <summary>Edit Profile popup (Galactic Commanders Collection): animated live preview, AVATAR / FRAME tabs, 4-column scrollable grid,
    /// selected item info with price, the contextual action (EQUIP / BUY / IN USE...), the purchase confirmation and the rarity reveal.
    /// Built by AlienDefense/Cosmetics/7; logic in EditProfilePresenter.</summary>
    public sealed class EditProfileView : MonoBehaviour
    {
        [SerializeField] private GameObject _root;
        [SerializeField] private SocialFade _fade;
        [SerializeField] private Button _close;
        [SerializeField] private Button _backdrop;
        [SerializeField] private CosmeticAvatarView _preview;
        [SerializeField] private TextMeshProUGUI _name;
        [SerializeField] private TextMeshProUGUI _rarity;
        [SerializeField] private TextMeshProUGUI _lore;
        [SerializeField] private TextMeshProUGUI _requirement;
        [SerializeField] private GameObject _progressRoot;
        [SerializeField] private Image _progressFill;
        [SerializeField] private TextMeshProUGUI _counter;
        [SerializeField] private Button[] _tabs = Array.Empty<Button>();
        [SerializeField] private Image[] _tabBackgrounds = Array.Empty<Image>();
        [SerializeField] private Sprite _tabActive;
        [SerializeField] private Sprite _tabIdle;
        [SerializeField] private ScrollRect _scroll;
        [SerializeField] private RectTransform _content;
        [SerializeField] private CosmeticTileView _tileTemplate;
        [SerializeField] private Button _action;
        [SerializeField] private Image _actionBackground;
        [SerializeField] private TextMeshProUGUI _actionLabel;
        [SerializeField] private Image _actionIcon;
        [SerializeField] private Sprite _actionActive;
        [SerializeField] private Sprite _actionIdle;
        [SerializeField] private Sprite _actionBuy;
        [SerializeField] private GameObject _spinner;

        [Header("Currency")]
        [SerializeField] private Sprite _coinIcon;
        [SerializeField] private Sprite _gemIcon;

        [Header("Purchase confirmation")]
        [SerializeField] private GameObject _confirmRoot;
        [SerializeField] private CosmeticAvatarView _confirmPreview;
        [SerializeField] private TextMeshProUGUI _confirmName;
        [SerializeField] private TextMeshProUGUI _confirmRarity;
        [SerializeField] private Image _confirmPriceIcon;
        [SerializeField] private TextMeshProUGUI _confirmPrice;
        [SerializeField] private TextMeshProUGUI _confirmBalance;
        [SerializeField] private Button _confirmOk;
        [SerializeField] private Button _confirmCancel;
        [SerializeField] private Button _confirmBackdrop;

        [Header("Reveal")]
        [SerializeField] private GameObject _revealRoot;
        [SerializeField] private CosmeticAvatarView _revealPreview;
        [SerializeField] private CosmeticFxPlayer _revealFx;
        [SerializeField] private TextMeshProUGUI _revealTitle;
        [SerializeField] private TextMeshProUGUI _revealName;
        [SerializeField] private Button _revealTap;

        [Header("Premium V2 (optional)")]
        [Tooltip("Capsule behind the rarity name, tinted with the rarity colour (text turns white for contrast).")]
        [SerializeField] private Image _rarityBadge;
        [Tooltip("Soft glow behind the preview, tinted with the rarity colour.")]
        [SerializeField] private Image _rarityGlow;
        [SerializeField] private TextMeshProUGUI _collectionTitle;
        [SerializeField] private string[] _collectionTitles = Array.Empty<string>();
        [Tooltip("Icon before the state line: equipped check / locked padlock (none for other states).")]
        [SerializeField] private Image _stateIcon;
        [SerializeField] private Sprite _stateEquippedIcon;
        [SerializeField] private Sprite _stateLockedIcon;
        [Tooltip("PREVIEW chip under the large preview while the shown item is not the equipped one (V2.1).")]
        [SerializeField] private GameObject _previewTag;

        public enum StateIcon
        {
            None,
            Equipped,
            Locked
        }

        private readonly List<CosmeticTileView> _tiles = new List<CosmeticTileView>();
        private bool _wired;
        private float _revealUntil = -1f;

        public event Action CloseClicked;
        public event Action<int> TabClicked;
        public event Action<int> TileClicked;
        public event Action ActionClicked;
        public event Action ConfirmClicked;
        public event Action ConfirmCancelled;

        public bool IsOpen => _root != null && _root.activeSelf;
        public bool IsConfirmOpen => _confirmRoot != null && _confirmRoot.activeSelf;
        public bool IsRevealOpen => _revealRoot != null && _revealRoot.activeSelf;
        public Sprite CoinIcon => _coinIcon;
        public Sprite GemIcon => _gemIcon;

        private void Wire()
        {
            if (_wired) return;
            _wired = true;
            if (_close != null) _close.onClick.AddListener(() => CloseClicked?.Invoke());
            if (_backdrop != null) _backdrop.onClick.AddListener(() => CloseClicked?.Invoke());
            for (int i = 0; i < _tabs.Length; i++)
            {
                int k = i;
                if (_tabs[i] != null) _tabs[i].onClick.AddListener(() => TabClicked?.Invoke(k));
            }

            if (_action != null) _action.onClick.AddListener(() => ActionClicked?.Invoke());
            if (_confirmOk != null) _confirmOk.onClick.AddListener(() => ConfirmClicked?.Invoke());
            if (_confirmCancel != null) _confirmCancel.onClick.AddListener(() => ConfirmCancelled?.Invoke());
            if (_confirmBackdrop != null) _confirmBackdrop.onClick.AddListener(() => ConfirmCancelled?.Invoke());
            if (_revealTap != null) _revealTap.onClick.AddListener(HideReveal);
            if (_tileTemplate != null) _tileTemplate.gameObject.SetActive(false);
        }

        public void Show()
        {
            Wire();
            if (_root != null) _root.SetActive(true);
            HideConfirm();
            HideReveal();
            _fade?.Play();
        }

        public void Hide()
        {
            HideConfirm();
            HideReveal();
            _preview?.SetEffects(null, null);
            if (_root != null) _root.SetActive(false);
        }

        private void Update()
        {
            if (_revealUntil > 0f && Time.unscaledTime > _revealUntil) HideReveal();
        }

        /// <summary>Settings > Reduced Motion: every effect player in the popup (preview, confirmation, reveal) shows static art.</summary>
        private bool _reducedMotion;

        /// <summary>Collection grid: the tile shows its own animation (same profiles as the preview, Light tier).</summary>
        public void SetTileEffects(int index, string avatarId, string frameId)
        {
            if (index < 0 || index >= _tiles.Count) return;
            CosmeticFxLibrary library = _preview != null && _preview.Fx != null ? _preview.Fx.Library : _revealFx != null ? _revealFx.Library : null;
            _tiles[index].SetEffects(library, avatarId, frameId, _reducedMotion);
        }

        public void SetReducedMotion(bool reduced)
        {
            _reducedMotion = reduced;
            _preview?.SetCharacterMotion(!reduced);
            foreach (CosmeticTileView t in _tiles)
            {
                if (t != null) t.SetReducedMotion(reduced);
            }

            _preview?.Fx?.SetReducedMotion(reduced);
            _confirmPreview?.Fx?.SetReducedMotion(reduced);
            _revealPreview?.Fx?.SetReducedMotion(reduced);
            _revealFx?.SetReducedMotion(reduced);
        }

        public void SetTab(int selected)
        {
            for (int i = 0; i < _tabBackgrounds.Length; i++)
            {
                if (_tabBackgrounds[i] != null) _tabBackgrounds[i].sprite = i == selected ? _tabActive : _tabIdle;
            }

            if (_collectionTitle != null && selected >= 0 && selected < _collectionTitles.Length) _collectionTitle.text = _collectionTitles[selected];
        }

        /// <summary>Pooled tiles: created once, reused for both tabs.</summary>
        public CosmeticTileView Tile(int index)
        {
            Wire();
            while (_tiles.Count <= index)
            {
                CosmeticTileView t = Instantiate(_tileTemplate, _content);
                t.Clicked += i => TileClicked?.Invoke(i);
                _tiles.Add(t);
            }

            _tiles[index].gameObject.SetActive(true);
            return _tiles[index];
        }

        public void TrimTiles(int count)
        {
            for (int i = count; i < _tiles.Count; i++) _tiles[i].gameObject.SetActive(false);
        }

        public float ScrollPosition
        {
            get => _scroll != null ? _scroll.verticalNormalizedPosition : 1f;
            set
            {
                if (_scroll == null) return;
                Canvas.ForceUpdateCanvases();
                _scroll.verticalNormalizedPosition = Mathf.Clamp01(value);
            }
        }

        public void SetPreview(Sprite portrait, Sprite frame, string avatarId, string frameId)
        {
            _preview?.Set(portrait, frame);
            _preview?.SetCharacterMotion(!_reducedMotion);
            _preview?.SetEffects(avatarId, frameId);
        }

        public void SetInfo(string name, string rarity, Color rarityColor, string lore, string requirement, float progress01)
        {
            if (_name != null) { _name.richText = false; _name.text = name ?? string.Empty; }
            if (_rarity != null) { _rarity.text = rarity ?? string.Empty; _rarity.color = _rarityBadge != null ? Color.white : rarityColor; }
            if (_rarityBadge != null)
            {
                _rarityBadge.gameObject.SetActive(!string.IsNullOrEmpty(rarity));
                _rarityBadge.color = new Color(rarityColor.r * 0.78f, rarityColor.g * 0.78f, rarityColor.b * 0.78f, 1f);
            }

            if (_rarityGlow != null) _rarityGlow.color = new Color(rarityColor.r, rarityColor.g, rarityColor.b, 0.32f);
            if (_lore != null) _lore.text = lore ?? string.Empty;
            if (_requirement != null) _requirement.text = requirement ?? string.Empty;
            if (_progressRoot != null) _progressRoot.SetActive(progress01 >= 0f);
            if (_progressFill != null && progress01 >= 0f) _progressFill.fillAmount = Mathf.Clamp01(progress01);
        }

        /// <summary>State line icon (presentation only): equipped check, locked padlock, or none.</summary>
        public void SetStateIcon(StateIcon icon)
        {
            if (_stateIcon == null) return;
            Sprite s = icon == StateIcon.Equipped ? _stateEquippedIcon : icon == StateIcon.Locked ? _stateLockedIcon : null;
            _stateIcon.sprite = s;
            _stateIcon.gameObject.SetActive(s != null);
            if (s != null) HugStateText();
        }

        /// <summary>Keeps the state icon right before the (centred) state text instead of at the window edge.</summary>
        private void HugStateText()
        {
            if (_requirement == null) return;
            RectTransform text = _requirement.rectTransform, icon = _stateIcon.rectTransform;
            if (text.anchorMin != icon.anchorMin || text.anchorMax != icon.anchorMax) return; // different layouts: leave it
            float box = text.rect.width;
            float width = Mathf.Min(_requirement.GetPreferredValues(_requirement.text, box, 0f).x, box);
            float x = text.anchoredPosition.x - width * 0.5f - icon.rect.width * 0.5f - 12f;
            float leftmost = text.anchoredPosition.x - box * 0.5f - icon.rect.width * 0.5f;
            icon.anchoredPosition = new Vector2(Mathf.Max(x, leftmost), icon.anchoredPosition.y);
        }

        /// <summary>PREVIEW chip under the large preview: the shown item is only being looked at, not equipped.</summary>
        public void SetPreviewTag(bool previewing)
        {
            if (_previewTag != null) _previewTag.SetActive(previewing);
        }

        public void SetCounter(string text)
        {
            if (_counter != null) _counter.text = text ?? string.Empty;
        }

        /// <summary>Contextual action. icon != null shows a currency icon (BUY); buy = gold button.</summary>
        public void SetAction(string label, bool interactable, bool busy, Sprite icon = null, bool buy = false)
        {
            if (_actionLabel != null) _actionLabel.text = label ?? string.Empty;
            if (_action != null) _action.interactable = interactable && !busy;
            if (_actionBackground != null) _actionBackground.sprite = interactable && !busy ? (buy && _actionBuy != null ? _actionBuy : _actionActive) : _actionIdle;
            if (_actionIcon != null)
            {
                _actionIcon.gameObject.SetActive(icon != null);
                _actionIcon.sprite = icon;
            }

            KeepLabelClearOfIcon(icon != null);
            if (_spinner != null) _spinner.SetActive(busy);
        }

        private bool _labelMarginKnown;
        private Vector4 _labelMargin;

        /// <summary>A long label ("NOT ENOUGH DIAMOND") must not run under the currency icon at the button's left edge.</summary>
        private void KeepLabelClearOfIcon(bool iconShown)
        {
            if (_actionLabel == null) return;
            if (!_labelMarginKnown)
            {
                _labelMargin = _actionLabel.margin;
                _labelMarginKnown = true;
            }

            Vector4 m = _labelMargin;
            if (iconShown && _actionIcon != null)
            {
                RectTransform r = _actionIcon.rectTransform;
                if (Mathf.Approximately(r.anchorMin.x, 0f) && Mathf.Approximately(r.anchorMax.x, 0f))
                    m.x = Mathf.Max(m.x, r.anchoredPosition.x + r.rect.width * (1f - r.pivot.x) + 8f);
            }

            _actionLabel.margin = m;
        }

        public void ShowConfirm(Sprite portrait, Sprite frame, string avatarId, string frameId, string name, string rarity, Color rarityColor, Sprite currency, string price, string balance)
        {
            if (_confirmRoot == null) return;
            _confirmRoot.SetActive(true);
            _confirmPreview?.Set(portrait, frame);
            _confirmPreview?.SetEffects(avatarId, frameId);
            if (_confirmName != null) _confirmName.text = name;
            if (_confirmRarity != null) { _confirmRarity.text = rarity; _confirmRarity.color = rarityColor; }
            if (_confirmPriceIcon != null) _confirmPriceIcon.sprite = currency;
            if (_confirmPrice != null) _confirmPrice.text = price;
            if (_confirmBalance != null) _confirmBalance.text = balance;
            if (_confirmOk != null) _confirmOk.interactable = true;
        }

        public void SetConfirmBusy(bool busy)
        {
            if (_confirmOk != null) _confirmOk.interactable = !busy;
            if (_confirmCancel != null) _confirmCancel.interactable = !busy;
        }

        public void HideConfirm()
        {
            _confirmPreview?.SetEffects(null, null);
            if (_confirmRoot != null) _confirmRoot.SetActive(false);
        }

        /// <summary>Rarity reveal after a settled purchase; tap or wait to dismiss.</summary>
        public void ShowReveal(Sprite portrait, Sprite frame, string avatarId, string frameId, string title, string name, string revealProfileId, float seconds)
        {
            if (_revealRoot == null) return;
            _revealRoot.SetActive(true);
            _revealPreview?.Set(portrait, frame);
            _revealPreview?.SetEffects(avatarId, frameId);
            if (_revealFx != null && _revealFx.Library != null) _revealFx.PlayProfile(_revealFx.Library.Find(revealProfileId));
            if (_revealTitle != null) _revealTitle.text = title;
            if (_revealName != null) _revealName.text = name;
            _revealUntil = Time.unscaledTime + seconds;
        }

        public void HideReveal()
        {
            _revealUntil = -1f;
            _revealPreview?.SetEffects(null, null);
            _revealFx?.Stop();
            if (_revealRoot != null) _revealRoot.SetActive(false);
        }
    }
}
