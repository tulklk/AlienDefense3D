using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Saucers
{
    /// <summary>Galactic Saucer Hangar widgets (built by Editor menu 52). Pure view: raises events, shows what the
    /// presenter hands it, owns its own tweens (killed on close / disable - nothing runs while hidden).</summary>
    public sealed class SaucerHangarView : MonoBehaviour
    {
        [Header("Shell")]
        [SerializeField] private GameObject _root;
        [SerializeField] private Button _closeButton;
        [SerializeField] private Button _backButton;
        [SerializeField] private Button _evolutionTabButton;
        [SerializeField] private TMP_Text _coins;
        [SerializeField] private TMP_Text _gems;

        [Header("Showcase")]
        [SerializeField] private RawImage _preview;
        [SerializeField] private Image[] _stars = Array.Empty<Image>();
        [SerializeField] private Sprite _starOn;
        [SerializeField] private Sprite _starOff;
        [SerializeField] private TMP_Text _name;
        [SerializeField] private Image _namePlate;
        [SerializeField] private TMP_Text _rarity;
        [SerializeField] private TMP_Text _specialization;
        [SerializeField] private TMP_Text _status;
        [SerializeField] private SaucerAbilityRowView[] _abilities = Array.Empty<SaucerAbilityRowView>();
        [SerializeField] private Button _actionButton;
        [SerializeField] private Image _actionImage;
        [SerializeField] private TMP_Text _actionLabel;
        [SerializeField] private Button _upgradeButton;
        [SerializeField] private TMP_Text _upgradeLabel;

        [Header("Collection")]
        [SerializeField] private TMP_Text _ownedCount;
        [SerializeField] private RectTransform _grid;
        [SerializeField] private SaucerCardView _cardTemplate;
        [SerializeField] private ScrollRect _scroll;

        [Header("Unlock / upgrade popup")]
        [SerializeField] private GameObject _popup;
        [SerializeField] private RectTransform _popupPanel;
        [SerializeField] private TMP_Text _popupTitle;
        [SerializeField] private Button _popupClose;
        [SerializeField] private Button _popupConfirm;
        [SerializeField] private Image _popupConfirmImage;
        [SerializeField] private TMP_Text _popupConfirmLabel;
        [SerializeField] private Image _popupArt;
        [SerializeField] private Image _popupFrame;
        [SerializeField] private TMP_Text _popupName;
        [SerializeField] private TMP_Text _popupRarity;
        [SerializeField] private Image _popupProgressFill;
        [SerializeField] private TMP_Text _popupProgress;
        [SerializeField] private TMP_Text _popupMessage;
        [SerializeField] private TMP_Text _popupStars;
        [SerializeField] private GameObject _popupAbility;
        [SerializeField] private Image _popupAbilityIcon;
        [SerializeField] private TMP_Text _popupAbilityName;
        [SerializeField] private Image _popupCardIcon;

        [Header("Reveal")]
        [SerializeField] private GameObject _reveal;
        [SerializeField] private Button _revealSkip;
        [SerializeField] private RectTransform _revealRays;
        [SerializeField] private RectTransform _revealCard;
        [SerializeField] private Image _revealArt;
        [SerializeField] private Image _revealFrame;
        [SerializeField] private TMP_Text _revealHeadline;
        [SerializeField] private TMP_Text _revealName;
        [SerializeField] private Image[] _revealStars = Array.Empty<Image>();
        [SerializeField] private Button _revealEquip;
        [SerializeField] private Button _revealContinue;

        public event Action CloseRequested;
        public event Action EvolutionRequested;
        public event Action ActionRequested;
        public event Action UpgradeRequested;
        public event Action PopupConfirmRequested;
        public event Action PopupCloseRequested;
        public event Action RevealEquipRequested;
        public event Action RevealClosed;

        public RawImage Preview => _preview;
        public RectTransform Grid => _grid;
        public SaucerCardView CardTemplate => _cardTemplate;
        public ScrollRect Scroll => _scroll;
        public bool IsOpen => _root != null && _root.activeSelf;
        public bool IsPopupOpen => _popup != null && _popup.activeSelf;
        public bool IsRevealOpen => _reveal != null && _reveal.activeSelf;

        private bool _wired;
        private Sequence _popupTween;
        private Sequence _revealTween;
        private Tween _raysTween;

        private void Wire()
        {
            if (_wired) return;
            _wired = true;
            _closeButton?.onClick.AddListener(() => CloseRequested?.Invoke());
            _backButton?.onClick.AddListener(() => CloseRequested?.Invoke());
            _evolutionTabButton?.onClick.AddListener(() => EvolutionRequested?.Invoke());
            _actionButton?.onClick.AddListener(() => ActionRequested?.Invoke());
            _upgradeButton?.onClick.AddListener(() => UpgradeRequested?.Invoke());
            _popupConfirm?.onClick.AddListener(() => PopupConfirmRequested?.Invoke());
            _popupClose?.onClick.AddListener(() => PopupCloseRequested?.Invoke());
            _revealEquip?.onClick.AddListener(() => RevealEquipRequested?.Invoke());
            _revealContinue?.onClick.AddListener(HideReveal);
            _revealSkip?.onClick.AddListener(SkipReveal);
        }

        private void Awake() => Wire();

        private void OnDisable() => KillTweens();

        private void KillTweens()
        {
            _popupTween?.Kill(true);
            _revealTween?.Kill(true);
            _raysTween?.Kill();
            _popupTween = null;
            _revealTween = null;
            _raysTween = null;
        }

        public void Open()
        {
            Wire();
            if (_root != null) _root.SetActive(true);
            if (_popup != null) _popup.SetActive(false);
            if (_reveal != null) _reveal.SetActive(false);
        }

        public void Close()
        {
            KillTweens();
            if (_root != null) _root.SetActive(false);
            if (_popup != null) _popup.SetActive(false);
            if (_reveal != null) _reveal.SetActive(false);
        }

        public void SetWallet(int coins, int gems)
        {
            if (_coins != null) _coins.text = coins.ToString("N0");
            if (_gems != null) _gems.text = gems.ToString("N0");
        }

        public void SetStars(int stars, bool owned)
        {
            for (int i = 0; i < _stars.Length; i++)
            {
                if (_stars[i] == null) continue;
                _stars[i].sprite = i < stars ? _starOn : _starOff;
                _stars[i].color = owned ? Color.white : new Color(1f, 1f, 1f, 0.55f);
            }
        }

        public void SetDetail(string name, string rarityLabel, Color rarityColor, string specialization, string status, Color statusColor)
        {
            if (_name != null) _name.text = name;
            if (_namePlate != null) _namePlate.color = rarityColor;
            if (_rarity != null) { _rarity.text = rarityLabel; _rarity.color = Color.Lerp(rarityColor, Color.white, 0.35f); }
            if (_specialization != null) _specialization.text = specialization;
            if (_status != null) { _status.text = status; _status.color = statusColor; }
        }

        public int AbilityRowCount => _abilities.Length;
        public SaucerAbilityRowView GetAbilityRow(int i) => i >= 0 && i < _abilities.Length ? _abilities[i] : null;

        public void SetAction(string label, Color color, bool interactable)
        {
            if (_actionLabel != null) _actionLabel.text = label;
            if (_actionImage != null) _actionImage.color = color;
            if (_actionButton != null) _actionButton.interactable = interactable;
        }

        public void SetUpgrade(bool visible, string label)
        {
            if (_upgradeButton != null) _upgradeButton.gameObject.SetActive(visible);
            if (_upgradeLabel != null) _upgradeLabel.text = label;
        }

        public void SetOwnedCount(int owned, int total)
        {
            if (_ownedCount != null) _ownedCount.text = "Owned " + owned + "/" + total;
        }

        // ------------------------------------------------------------------ popup

        public struct PopupContent
        {
            public string Title, Name, Rarity, Progress, Message, Confirm, Stars, AbilityName;
            public Color RarityColor;
            public Sprite Art, AbilityIcon;
            public float Fill;
            public bool CanConfirm, ShowAbility;
        }

        public void ShowPopup(PopupContent c)
        {
            if (_popup == null) return;
            bool wasOpen = _popup.activeSelf;
            _popup.SetActive(true);
            if (_popupTitle != null) _popupTitle.text = c.Title;
            if (_popupArt != null) { _popupArt.sprite = c.Art; _popupArt.enabled = c.Art != null; }
            if (_popupCardIcon != null) { _popupCardIcon.sprite = c.Art; _popupCardIcon.enabled = c.Art != null; }
            if (_popupFrame != null) _popupFrame.color = c.RarityColor;
            if (_popupName != null) _popupName.text = c.Name;
            if (_popupRarity != null) { _popupRarity.text = c.Rarity; _popupRarity.color = Color.Lerp(c.RarityColor, Color.white, 0.3f); }
            if (_popupProgressFill != null) { SaucerCardView.SetFill(_popupProgressFill, c.Fill); _popupProgressFill.color = c.Fill >= 1f ? new Color(0.2f, 0.72f, 0.28f) : new Color(0.13f, 0.5f, 0.95f); }
            if (_popupCardIcon != null && _popupCardIcon.transform.parent != null && _popupCardIcon.transform.parent.parent != null)
            {
                Image thumb = _popupCardIcon.transform.parent.parent.GetComponent<Image>();
                if (thumb != null) thumb.color = c.RarityColor;
            }
            if (_popupProgress != null) _popupProgress.text = c.Progress;
            if (_popupMessage != null) _popupMessage.text = c.Message;
            if (_popupStars != null) _popupStars.text = c.Stars ?? string.Empty;
            if (_popupAbility != null) _popupAbility.SetActive(c.ShowAbility);
            if (_popupAbilityIcon != null) { _popupAbilityIcon.sprite = c.AbilityIcon; _popupAbilityIcon.enabled = c.AbilityIcon != null; }
            if (_popupAbilityName != null) _popupAbilityName.text = c.AbilityName ?? string.Empty;
            if (_popupConfirmLabel != null) _popupConfirmLabel.text = c.Confirm;
            if (_popupConfirm != null) _popupConfirm.interactable = c.CanConfirm;
            if (_popupConfirmImage != null) _popupConfirmImage.color = c.CanConfirm ? Color.white : new Color(0.6f, 0.62f, 0.68f, 1f);
            if (!wasOpen && _popupPanel != null)
            {
                _popupTween?.Kill(true);
                _popupPanel.localScale = Vector3.one * 0.85f;
                _popupTween = DOTween.Sequence().SetUpdate(true).Append(_popupPanel.DOScale(1f, 0.22f).SetEase(Ease.OutBack));
            }
        }

        public void HidePopup()
        {
            _popupTween?.Kill(true);
            if (_popup != null) _popup.SetActive(false);
        }

        public void SetPopupBusy(bool busy)
        {
            if (_popupConfirm != null && busy) _popupConfirm.interactable = false;
        }

        // ------------------------------------------------------------------ reveal

        /// <summary>SAUCER UNLOCKED / STAR UP reveal: dim, rays, card flip-in, rarity frame, stars one by one. Tap to skip.</summary>
        public void PlayReveal(string headline, string name, Sprite art, Color rarity, int stars, bool canEquip)
        {
            if (_reveal == null) return;
            KillTweens();
            _reveal.SetActive(true);
            if (_revealHeadline != null) _revealHeadline.text = headline;
            if (_revealName != null) _revealName.text = name;
            if (_revealArt != null) _revealArt.sprite = art;
            if (_revealFrame != null) _revealFrame.color = rarity;
            if (_revealEquip != null) _revealEquip.gameObject.SetActive(canEquip);
            for (int i = 0; i < _revealStars.Length; i++)
            {
                if (_revealStars[i] == null) continue;
                _revealStars[i].sprite = i < stars ? _starOn : _starOff;
                _revealStars[i].transform.localScale = Vector3.zero;
            }

            if (_revealRays != null) _raysTween = _revealRays.DORotate(new Vector3(0f, 0f, -360f), 14f, RotateMode.FastBeyond360).SetLoops(-1).SetEase(Ease.Linear).SetUpdate(true);
            _revealTween = DOTween.Sequence().SetUpdate(true);
            if (_revealCard != null)
            {
                _revealCard.localScale = new Vector3(0f, 1f, 1f);
                _revealTween.Append(_revealCard.DOScaleX(1f, 0.35f).SetEase(Ease.OutBack));
                _revealTween.Join(_revealCard.DOPunchScale(Vector3.one * 0.08f, 0.4f, 6, 0.6f).SetDelay(0.3f));
            }

            for (int i = 0; i < _revealStars.Length; i++)
            {
                if (_revealStars[i] == null) continue;
                _revealTween.Append(_revealStars[i].transform.DOScale(1f, 0.16f).SetEase(Ease.OutBack));
            }
        }

        private void SkipReveal()
        {
            if (_revealTween != null && _revealTween.IsActive() && _revealTween.IsPlaying())
            {
                _revealTween.Complete(true);
                return;
            }

            HideReveal();
        }

        public void HideReveal()
        {
            _revealTween?.Kill(true);
            _raysTween?.Kill();
            _revealTween = null;
            _raysTween = null;
            if (_reveal != null && _reveal.activeSelf)
            {
                _reveal.SetActive(false);
                RevealClosed?.Invoke();
            }
        }

#if UNITY_EDITOR
        public void EditorSetupShell(GameObject root, Button close, Button back, Button evolution, TMP_Text coins, TMP_Text gems)
        {
            _root = root; _closeButton = close; _backButton = back; _evolutionTabButton = evolution; _coins = coins; _gems = gems;
        }

        public void EditorSetupShowcase(RawImage preview, Image[] stars, Sprite starOn, Sprite starOff, TMP_Text name, Image namePlate, TMP_Text rarity,
            TMP_Text specialization, TMP_Text status, SaucerAbilityRowView[] abilities, Button action, Image actionImage, TMP_Text actionLabel,
            Button upgrade, TMP_Text upgradeLabel)
        {
            _preview = preview; _stars = stars; _starOn = starOn; _starOff = starOff; _name = name; _namePlate = namePlate; _rarity = rarity;
            _specialization = specialization; _status = status; _abilities = abilities; _actionButton = action; _actionImage = actionImage;
            _actionLabel = actionLabel; _upgradeButton = upgrade; _upgradeLabel = upgradeLabel;
        }

        public void EditorSetupCollection(TMP_Text owned, RectTransform grid, SaucerCardView template, ScrollRect scroll)
        {
            _ownedCount = owned; _grid = grid; _cardTemplate = template; _scroll = scroll;
        }

        public void EditorSetupPopup(GameObject popup, RectTransform panel, TMP_Text title, Button close, Button confirm, Image confirmImage, TMP_Text confirmLabel,
            Image art, Image frame, TMP_Text name, TMP_Text rarity, Image fill, TMP_Text progress, TMP_Text message, TMP_Text stars, GameObject ability,
            Image abilityIcon, TMP_Text abilityName)
        {
            _popup = popup; _popupPanel = panel; _popupTitle = title; _popupClose = close; _popupConfirm = confirm; _popupConfirmImage = confirmImage;
            _popupConfirmLabel = confirmLabel; _popupArt = art; _popupFrame = frame; _popupName = name; _popupRarity = rarity; _popupProgressFill = fill;
            _popupProgress = progress; _popupMessage = message; _popupStars = stars; _popupAbility = ability; _popupAbilityIcon = abilityIcon;
            _popupAbilityName = abilityName;
        }

        public void EditorSetupPopupCardIcon(Image icon) => _popupCardIcon = icon;

        public void EditorSetupReveal(GameObject reveal, Button skip, RectTransform rays, RectTransform card, Image art, Image frame, TMP_Text headline, TMP_Text name,
            Image[] stars, Button equip, Button cont)
        {
            _reveal = reveal; _revealSkip = skip; _revealRays = rays; _revealCard = card; _revealArt = art; _revealFrame = frame; _revealHeadline = headline;
            _revealName = name; _revealStars = stars; _revealEquip = equip; _revealContinue = cont;
        }
#endif
    }
}
