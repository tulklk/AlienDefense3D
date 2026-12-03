using AlienDefense.Towers;
using AlienDefense.UI.Defense;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI
{
    /// <summary>Everything one Choose Tower card shows, built by TowerChoicePresenter from a TowerDefinition and the
    /// player's progression. Never read back - the card's slot index travels through TowerChoiceView.CardClicked.</summary>
    public readonly struct TowerChoiceCardData
    {
        public readonly string Name;
        public readonly string Tagline;
        public readonly Sprite Preview;
        public readonly TowerRarity Rarity;
        public readonly TowerElement Element;

        /// <summary>Optional badge picture when the visual config has none for the element (Stats Type Icon).</summary>
        public readonly Sprite ElementIconFallback;

        /// <summary>"Lvl. 3" / "MAX" from the Defense tab level (meta, permanent). Null = bar left empty. Unrelated to
        /// the in-battle Energy price below.</summary>
        public readonly string LevelLabel;

        /// <summary>The Defense tab upgrade for this tower is affordable right now.</summary>
        public readonly bool CanUpgrade;

        /// <summary>In-battle Energy price (TowerDefinition level 1 Energy Cost).</summary>
        public readonly int Cost;

        /// <summary>Energy usable for it right now: the node's charge + what the player carries.</summary>
        public readonly int Available;

        public readonly TowerAffordability State;

        public bool Affordable => State == TowerAffordability.Affordable;
        public bool Locked => State == TowerAffordability.Locked;
        public int Missing => Mathf.Max(0, Cost - Available);

        public TowerChoiceCardData(string name, string tagline, Sprite preview, TowerRarity rarity, TowerElement element,
            Sprite elementIconFallback, string levelLabel, bool canUpgrade, int cost, int available, TowerAffordability state)
        {
            Name = name;
            Tagline = tagline;
            Preview = preview;
            Rarity = rarity;
            Element = element;
            ElementIconFallback = elementIconFallback;
            LevelLabel = levelLabel;
            CanUpgrade = canUpgrade;
            Cost = cost;
            Available = available;
            State = state;
        }

        public bool IsEmpty => string.IsNullOrEmpty(Name) && Preview == null;
    }

    /// <summary>One card of the Choose Tower hand, in the style of the painted Mortar card: blue frame, title on top,
    /// the tower large in the middle, a one-line tagline, the element badge bottom-left and the level on the bar.
    /// The panel keeps three of these and rebinds them (no Instantiate / Destroy per deal); Bind resets every piece of
    /// state so nothing of the previous tower survives. Listeners are owned by TowerChoiceView and added once.
    /// Animations run on unscaled time (the game clock is paused while the panel is open).</summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class TowerChoiceCardView : MonoBehaviour
    {
        [SerializeField]
        private Button _button;

        [SerializeField]
        [Tooltip("The card's visuals (scaled / faded by the animations). The button object itself is the layout slot.")]
        private RectTransform _visualRoot;

        [SerializeField]
        private CanvasGroup _group;

        [SerializeField]
        [Tooltip("Rarity colours, element colours and badges - shared with the Defense tab cards.")]
        private TowerCardVisualConfig _look;

        [Header("Parts")]
        [SerializeField]
        private Image _frame;

        [SerializeField]
        [Tooltip("White copy of the frame's light border band, tinted by rarity (hidden for Standard - the frame's own " +
            "cyan stays).")]
        private Image _rarityRing;

        [SerializeField]
        [Tooltip("Soft glow around the card, tinted by rarity.")]
        private Image _rarityGlow;

        [SerializeField]
        [Tooltip("Light behind the tower, tinted by element.")]
        private Image _previewGlow;

        [SerializeField]
        private Image _preview;

        [SerializeField]
        [Tooltip("Shown when the tower has no picture at all.")]
        private Sprite _placeholder;

        [SerializeField]
        private TMP_Text _name;

        [SerializeField]
        private Image _rarityPill;

        [SerializeField]
        private TMP_Text _rarityLabel;

        [SerializeField]
        private TMP_Text _tagline;

        [SerializeField]
        private Image _elementIcon;

        [SerializeField]
        private TMP_Text _level;

        [SerializeField]
        [Tooltip("Optional. Green arrow when the tower's Defense tab level-up is affordable.")]
        private GameObject _upgradeIndicator;

        [SerializeField]
        [Tooltip("Optional. Dark cover + lock for a locked tower (the pool normally only holds playable towers).")]
        private GameObject _lockedOverlay;

        [SerializeField]
        private Image _selectedGlow;

        [Header("Energy cost")]
        [SerializeField]
        [Tooltip("Dark pill under the tower holding the Energy price and the READY / Need N / Capacity state.")]
        private Image _costPill;

        [SerializeField]
        [Tooltip("The game's Energy ball icon.")]
        private Image _costIcon;

        [SerializeField]
        private TMP_Text _costText;

        [SerializeField]
        private TMP_Text _statusText;

        [SerializeField]
        [Tooltip("Light dark cover over a card that cannot be built yet (the rarity frame keeps its colour).")]
        private Image _dimOverlay;

        [SerializeField, Range(0f, 0.6f)]
        private float _dimAlpha = 0.36f;

        [SerializeField]
        private Color _readyColor = new Color(0.36f, 1f, 0.62f, 1f);

        [SerializeField]
        private Color _missingColor = new Color(1f, 0.58f, 0.2f, 1f);

        [SerializeField]
        private Color _capacityColor = new Color(1f, 0.85f, 0.25f, 1f);

        [SerializeField]
        private Color _lockedColor = new Color(0.7f, 0.72f, 0.76f, 1f);

        [SerializeField]
        private Color _deniedFlash = new Color(1f, 0.25f, 0.2f, 1f);

        [SerializeField]
        private Color _pillColor = new Color(0.02f, 0.06f, 0.18f, 0.88f);

        [SerializeField]
        private Color _pillReadyColor = new Color(0.02f, 0.2f, 0.16f, 0.9f);

        [Header("Look")]
        [SerializeField]
        [Tooltip("Tower picture tint while it cannot be built yet - light, the tower must stay readable.")]
        private Color _unaffordableTint = new Color(0.78f, 0.8f, 0.86f, 1f);

        [SerializeField, Range(0f, 1f)]
        private float _previewGlowAlpha = 0.3f;

        [SerializeField, Range(0f, 1f)]
        private float _rarityGlowAlpha = 0.6f;

        [SerializeField, Range(0f, 1f)]
        private float _rarityRingAlpha = 0.9f;

        [SerializeField, Range(0.5f, 2f)]
        [Tooltip("Upgrade arrow pulse: 1 -> 1.1 -> 1 over this many seconds.")]
        private float _arrowPulsePeriod = 1f;

        private Tween _tween;
        private Tween _pulse;
        private Tween _arrowPulse;
        private Tween _denyTween;
        private Color _costColor = Color.white;
        private TowerAffordability _state;
        private Color _selectedColor = new Color(0.49f, 1f, 0.88f, 1f);

        public Button Button => _button;

        /// <summary>Shows the tower. Resets selection, scale, alpha and every label / picture first.</summary>
        public void Bind(in TowerChoiceCardData data)
        {
            KillTweens();
            gameObject.SetActive(true);
            SetVisualScale(1f);
            SetAlpha(1f);
            SetSelectedVisual(false);

            TowerCardVisualConfig.Palette palette = _look != null ? _look.GetPalette(data.Rarity) : default;
            TowerCardVisualConfig.ElementLook element = _look != null
                ? _look.GetElement(data.Element)
                : new TowerCardVisualConfig.ElementLook { Color = Color.white };
            if (_look != null)
            {
                _selectedColor = _look.SelectedFrame;
            }

            SetText(_name, data.Name);
            SetText(_tagline, data.Tagline);
            SetText(_rarityLabel, RarityName(data.Rarity));
            if (_rarityPill != null)
            {
                _rarityPill.color = WithAlpha(Color.Lerp(palette.Glow, Color.black, 0.15f), 0.95f);
            }

            if (_rarityGlow != null)
            {
                _rarityGlow.color = WithAlpha(palette.Glow, _rarityGlowAlpha);
            }

            if (_rarityRing != null)
            {
                // Standard keeps the Mortar card's own cyan border; the others recolour it (Legendary = gold).
                _rarityRing.enabled = data.Rarity != TowerRarity.Common;
                _rarityRing.color = WithAlpha(Color.Lerp(palette.Glow, Color.white, 0.1f), _rarityRingAlpha);
            }

            if (_previewGlow != null)
            {
                _previewGlow.color = WithAlpha(element.Color, _previewGlowAlpha);
            }

            Sprite badge = element.Icon != null ? element.Icon : data.ElementIconFallback;
            if (_elementIcon != null)
            {
                _elementIcon.sprite = badge;
                _elementIcon.enabled = badge != null;
            }

            if (_preview != null)
            {
                Sprite picture = data.Preview != null ? data.Preview : _placeholder;
                _preview.sprite = picture;
                _preview.enabled = picture != null;
            }

            ApplyAffordability(data);
            if (_level != null)
            {
                _level.text = data.LevelLabel ?? string.Empty;
                _level.gameObject.SetActive(!string.IsNullOrEmpty(data.LevelLabel));
            }

            if (_upgradeIndicator != null)
            {
                bool upgrade = data.CanUpgrade && !data.Locked;
                _upgradeIndicator.SetActive(upgrade);
                _upgradeIndicator.transform.localScale = Vector3.one;
                if (upgrade)
                {
                    _arrowPulse = _upgradeIndicator.transform.DOScale(1.1f, _arrowPulsePeriod * 0.5f)
                        .SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine).SetUpdate(true).SetLink(gameObject);
                }
            }

            if (_lockedOverlay != null)
            {
                _lockedOverlay.SetActive(data.Locked);
            }

            if (_button != null)
            {
                _button.interactable = true; // every tap answers: build, or say what is missing
            }

            _state = data.State;
        }

        /// <summary>Cost pill ("⚡ 10 READY" / "⚡ 13/17 Need 4" / "⚡ 17 Capacity" / "Locked") and the soft dim of a
        /// card that cannot be built yet. The rarity frame keeps its colour; only a light overlay goes on top, and the
        /// tower stays clearly visible.</summary>
        private void ApplyAffordability(in TowerChoiceCardData data)
        {
            bool ready = data.State == TowerAffordability.Affordable;
            if (_frame != null)
            {
                _frame.color = Color.white;
            }

            if (_preview != null)
            {
                _preview.color = data.Locked ? new Color(0.35f, 0.38f, 0.45f, 1f) : ready ? Color.white : _unaffordableTint;
            }

            if (_elementIcon != null)
            {
                _elementIcon.color = Color.white;
            }

            float textAlpha = ready ? 1f : 0.85f;
            SetAlpha(_name, textAlpha);
            SetAlpha(_tagline, textAlpha);
            SetAlpha(_level, textAlpha);

            if (_dimOverlay != null)
            {
                _dimOverlay.enabled = !ready;
                _dimOverlay.color = new Color(0f, 0.02f, 0.08f, data.Locked ? 0.5f : _dimAlpha);
            }

            Color stateColor;
            string cost;
            string status;
            switch (data.State)
            {
                case TowerAffordability.Affordable:
                    stateColor = _readyColor;
                    cost = data.Cost.ToString();
                    status = "READY";
                    break;
                case TowerAffordability.NotEnoughEnergy:
                    stateColor = _missingColor;
                    cost = data.Available + "/" + data.Cost;
                    status = "Need " + data.Missing;
                    break;
                case TowerAffordability.CapacityTooLow:
                    stateColor = _capacityColor;
                    cost = data.Cost.ToString();
                    status = "Capacity";
                    break;
                default:
                    stateColor = _lockedColor;
                    cost = data.Cost.ToString();
                    status = "Locked";
                    break;
            }

            _costColor = data.State == TowerAffordability.Affordable ? Color.white : stateColor;
            if (_costText != null)
            {
                _costText.text = cost;
                _costText.color = _costColor;
            }

            if (_statusText != null)
            {
                _statusText.text = status;
                _statusText.color = stateColor;
            }

            if (_costPill != null)
            {
                _costPill.color = ready ? _pillReadyColor : _pillColor;
            }

            if (_costIcon != null)
            {
                _costIcon.color = data.Locked ? new Color(0.6f, 0.6f, 0.6f, 1f) : Color.white;
            }
        }

        /// <summary>Tap on a card that cannot be built: a short shake (-5, +5, -3, 0 px) and the cost flashes red.</summary>
        public void PlayDenied()
        {
            Transform t = _visualRoot != null ? _visualRoot : transform;
            _denyTween?.Kill(true);
            Vector3 rest = t.localPosition;
            Sequence shake = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
            foreach (float x in new[] { -5f, 5f, -3f, 0f })
            {
                shake.Append(t.DOLocalMoveX(rest.x + x, 0.05f).SetEase(Ease.OutQuad));
            }

            if (_costText != null)
            {
                _costText.color = _deniedFlash;
                shake.Insert(0.12f, DOTween.To(() => _costText.color, c => _costText.color = c, _costColor, 0.2f));
            }

            shake.OnKill(() => t.localPosition = new Vector3(rest.x, t.localPosition.y, t.localPosition.z));
            _denyTween = shake;
        }

        /// <summary>The card just became affordable while the panel is open: green flash + 1 -> 1.04 -> 1.</summary>
        public void PlayBecameReady()
        {
            if (_costPill != null)
            {
                _costPill.color = Color.white;
                DOTween.To(() => _costPill.color, c => _costPill.color = c, _pillReadyColor, 0.25f).SetUpdate(true).SetLink(gameObject);
            }

            Transform t = _visualRoot != null ? _visualRoot : transform;
            Sequence pop = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
            pop.Append(t.DOScale(1.04f, 0.12f).SetEase(Ease.OutQuad));
            pop.Append(t.DOScale(1f, 0.13f).SetEase(Ease.InOutSine));
        }

        public TowerAffordability State => _state;

        /// <summary>Hides an unused slot (fewer towers available than slots).</summary>
        public void Clear()
        {
            KillTweens();
            SetSelectedVisual(false);
            gameObject.SetActive(false);
        }

        /// <summary>Tap feedback: 1 -> 0.96 -> SelectedScale with the selection glow, then a slow soft pulse. Returns
        /// the pop so the caller can wait for it.</summary>
        public Tween PlaySelect(float duration)
        {
            KillCardTweens();
            SetSelectedVisual(true);
            float selected = _look != null ? _look.SelectedScale : 1.04f;
            float half = Mathf.Max(0.02f, duration * 0.4f);
            Sequence sequence = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
            sequence.Append(ScaleTo(0.96f, half).SetEase(Ease.OutQuad));
            sequence.Append(ScaleTo(selected, duration - half).SetEase(Ease.OutBack));
            if (_selectedGlow != null)
            {
                _selectedGlow.color = WithAlpha(_selectedColor, 0f);
                sequence.Join(DOTween.To(() => _selectedGlow.color.a, a => _selectedGlow.color = WithAlpha(_selectedColor, a), 1f, duration - half));
                sequence.OnComplete(() =>
                {
                    _pulse = DOTween.To(() => _selectedGlow.color.a, a => _selectedGlow.color = WithAlpha(_selectedColor, a), 0.6f, 0.45f)
                        .SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine).SetUpdate(true).SetLink(gameObject);
                });
            }

            _tween = sequence;
            return sequence;
        }

        /// <summary>Reroll, first half: the old tower shrinks and fades out.</summary>
        public Tween PlayOut(float duration)
        {
            KillCardTweens();
            Sequence sequence = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
            sequence.Join(ScaleTo(0.9f, duration).SetEase(Ease.InQuad));
            sequence.Join(FadeTo(0f, duration));
            _tween = sequence;
            return sequence;
        }

        /// <summary>Opening / reroll second half: 0.9 -> 1 with a fade in, after <paramref name="delay"/>.</summary>
        public Tween PlayIn(float duration, float delay)
        {
            KillCardTweens();
            SetVisualScale(0.9f);
            SetAlpha(0f);
            Sequence sequence = DOTween.Sequence().SetUpdate(true).SetLink(gameObject).SetDelay(delay);
            sequence.Join(ScaleTo(1f, duration).SetEase(Ease.OutCubic));
            sequence.Join(FadeTo(1f, duration * 0.8f));
            _tween = sequence;
            return sequence;
        }

        /// <summary>Snaps the running animation to its end (the panel is closing or being re-dealt).</summary>
        public void CompleteAnimation()
        {
            _tween?.Complete(true);
        }

        private Tween ScaleTo(float target, float duration)
        {
            Transform t = _visualRoot != null ? _visualRoot : transform;
            return t.DOScale(target, duration);
        }

        private Tween FadeTo(float target, float duration)
        {
            if (_group == null)
            {
                return DOTween.Sequence();
            }

            return DOTween.To(() => _group.alpha, a => _group.alpha = a, target, duration);
        }

        private void SetVisualScale(float scale)
        {
            Transform t = _visualRoot != null ? _visualRoot : transform;
            t.localScale = new Vector3(scale, scale, 1f);
        }

        private void SetAlpha(float alpha)
        {
            if (_group != null)
            {
                _group.alpha = alpha;
            }
        }

        private void SetSelectedVisual(bool on)
        {
            _pulse?.Kill();
            _pulse = null;
            if (_selectedGlow != null)
            {
                _selectedGlow.color = WithAlpha(_selectedColor, on ? 1f : 0f);
                _selectedGlow.enabled = on;
            }
        }

        /// <summary>Everything, including the upgrade arrow's pulse (rebind / hide).</summary>
        private void KillTweens()
        {
            KillCardTweens();
            _arrowPulse?.Kill();
            _arrowPulse = null;
        }

        /// <summary>Card pop / fade / selection pulse only - the upgrade arrow keeps pulsing.</summary>
        private void KillCardTweens()
        {
            _tween?.Kill();
            _tween = null;
            _pulse?.Kill();
            _pulse = null;
        }

        private static string RarityName(TowerRarity rarity)
        {
            switch (rarity)
            {
                case TowerRarity.Rare: return "RARE";
                case TowerRarity.Epic: return "EPIC";
                case TowerRarity.Legendary: return "LEGENDARY";
                default: return "STANDARD";
            }
        }

        private static void SetText(TMP_Text text, string value)
        {
            if (text != null)
            {
                text.text = value ?? string.Empty;
            }
        }

        private static void SetAlpha(TMP_Text text, float alpha)
        {
            if (text != null)
            {
                text.alpha = alpha;
            }
        }

        private static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }

        private void OnDisable()
        {
            KillTweens();
            SetVisualScale(1f);
        }
    }
}
