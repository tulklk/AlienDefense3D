using System;
using AlienDefense.Towers;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AlienDefense.UI.Defense
{
    /// <summary>One Tower Collection card - an "Alien Tech Display Case": metal chamfered frame tinted by rarity, dark
    /// display panel with a blueprint grid, a radial glow in the tower's element colour, a holographic platform under
    /// the tower, a bottom info strip (element badge + name) and corner badges (level, NEW, upgrade, lock / event).
    /// Locked and event cards add an overlay with how the tower is obtained.
    ///
    /// One prefab, every state driven by TowerCardData (Bind). Animations are DOTween on plain UI images: the ring
    /// turns slowly, the upgrade badge pulses, Epic / Legendary / Event cards get a few sparkles and a slow scan
    /// line, the selected card gets the scan, a glow and a float. Nothing runs in Update; every tween is killed when
    /// the card is rebound or disabled. Built by AlienDefense/Setup/36. Build Tower Cards.</summary>
    public sealed class TowerCardView : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
        /// <summary>Design size the Content is authored at; the Fit node scales it to the grid cell.</summary>
        public static readonly Vector2 DesignSize = new Vector2(240f, 328f);

        [SerializeField] private TowerCardVisualConfig _config;

        [Header("Structure")]
        [SerializeField] private RectTransform _fit;
        [SerializeField] private RectTransform _content;

        [Header("Background")]
        [SerializeField] private Image _basePanel;
        [SerializeField] private Image _blueprintGrid;
        [SerializeField] private Image _hexPattern;
        [SerializeField] private Image _rarityGlow;
        [SerializeField] private Image _radialGlow;
        [SerializeField] private Image[] _circuitDecor = Array.Empty<Image>();

        [Header("Frame")]
        [SerializeField] private Image _frameBase;
        [SerializeField] private Image _frameLight;
        [SerializeField] private Image[] _corners = Array.Empty<Image>();

        [Header("Tower")]
        [SerializeField] private RectTransform _platform;
        [SerializeField] private Image _platformRing;
        [SerializeField] private Image _platformDisc;
        [SerializeField] private Image _towerShadow;
        [SerializeField] private Image _towerPreview;
        [SerializeField] private RectTransform _scanLine;
        [SerializeField] private Image _scanLineImage;

        [Header("Top")]
        [SerializeField] private GameObject _levelBadge;
        [SerializeField] private Image _levelBadgeImage;
        [SerializeField] private TMP_Text _levelText;
        [SerializeField] private GameObject _newBadge;
        [SerializeField] private GameObject _lockBadge;
        [SerializeField] private Image _lockGlyph;
        [SerializeField] private GameObject _upgradeBadge;
        [SerializeField] private GameObject _eventBadge;
        [SerializeField] private TMP_Text _eventBadgeText;

        [Header("Bottom")]
        [SerializeField] private Image _infoStrip;
        [SerializeField] private GameObject _elementBadge;
        [SerializeField] private Image _elementRing;
        [SerializeField] private Image _elementIcon;
        [SerializeField] private TMP_Text _towerName;

        [Header("Locked / event")]
        [SerializeField] private GameObject _lockedOverlay;
        [SerializeField] private Image _lockDarkOverlay;
        [SerializeField] private TMP_Text _lockedLabel;
        [SerializeField] private Image _lockedLabelBack;
        [SerializeField] private GameObject _requirementGroup;
        [SerializeField] private Image _unlockSourceIcon;
        [SerializeField] private TMP_Text _unlockTitle;
        [SerializeField] private TMP_Text _unlockRequirement;
        [SerializeField] private GameObject _eventOverlay;
        [SerializeField] private Image _eventPattern;

        [Header("Effects")]
        [SerializeField] private Image _selectedGlow;
        [SerializeField] private Image[] _sparkles = Array.Empty<Image>();

        [Header("Icons")]
        [SerializeField] private Sprite _lockSprite;
        [SerializeField] private Sprite _calendarSprite;
        [SerializeField] private Sprite _coinSprite;

        private TowerCardData _data;
        private bool _selected;
        private bool _pressed;
        private Vector2 _towerRestPosition;
        private bool _towerRestCached;

        private Tween _ringTween;
        private Tween _upgradeTween;
        private Tween _newTween;
        private Tween _scanTween;
        private Tween _pulseTween;
        private Tween _floatTween;
        private Tween _scaleTween;
        private Tween _shakeTween;
        private Sequence _sparkleSequence;

        /// <summary>Raised on tap with the bound data (never null).</summary>
        public event Action<TowerCardView, TowerCardData> Clicked;

        public TowerCardData Data => _data;
        public bool IsSelected => _selected;
        public TowerCardVisualConfig Config => _config;

        private void Awake()
        {
            CacheTowerRest();
        }

        private void OnEnable()
        {
            FitToCell();
            if (_data != null)
            {
                StartAmbient();
            }
        }

        private void OnDisable()
        {
            KillAll();
            if (_content != null)
            {
                _content.localScale = _selected ? Vector3.one * SelectedScale : Vector3.one;
                _content.anchoredPosition = Vector2.zero;
            }
        }

        private void OnDestroy()
        {
            KillAll();
        }

        private void OnRectTransformDimensionsChange()
        {
            FitToCell();
        }

        // ------------------------------------------------------------------ binding

        public void Bind(TowerCardData data)
        {
            _data = data;
            _selected = false;
            KillAll();
            if (data == null || _config == null)
            {
                return;
            }

            CacheTowerRest();
            if (_content != null)
            {
                _content.localScale = Vector3.one;
                _content.anchoredPosition = Vector2.zero;
            }

            ApplyLook();
            if (isActiveAndEnabled)
            {
                StartAmbient();
            }
        }

        /// <summary>Selected = brighter frame, outer glow, a small scale-up, the scan line and a float.</summary>
        public void SetSelected(bool selected, bool animate = true)
        {
            if (_selected == selected || _data == null)
            {
                return;
            }

            _selected = selected;
            ApplyFrameColors();
            if (_selectedGlow != null)
            {
                _selectedGlow.gameObject.SetActive(selected);
            }

            _scaleTween?.Kill();
            if (_content != null)
            {
                float target = selected ? SelectedScale : 1f;
                if (animate && isActiveAndEnabled)
                {
                    _scaleTween = _content.DOScale(target, _config.SelectDuration).SetEase(Ease.OutBack).SetUpdate(true).SetLink(gameObject);
                }
                else
                {
                    _content.localScale = Vector3.one * target;
                }
            }

            if (isActiveAndEnabled)
            {
                RestartScanAndFloat();
            }
        }

        /// <summary>The "not available" nudge for locked / event cards (x +-5 px).</summary>
        public void PlayShake()
        {
            if (_content == null || !isActiveAndEnabled)
            {
                return;
            }

            _shakeTween?.Kill(true);
            _content.anchoredPosition = Vector2.zero;
            _shakeTween = _content.DOPunchPosition(new Vector3(5f, 0f, 0f), 0.3f, 14, 0.6f).SetUpdate(true).SetLink(gameObject)
                .OnComplete(() => _content.anchoredPosition = Vector2.zero);
        }

        /// <summary>Drops the NEW badge (the presenter clears the save record).</summary>
        public void ClearNew()
        {
            if (_data != null)
            {
                _data.IsNew = false;
            }

            _newTween?.Kill();
            if (_newBadge != null)
            {
                _newBadge.SetActive(false);
            }
        }

        private float SelectedScale => _config != null ? _config.SelectedScale : 1.04f;

        private void ApplyLook()
        {
            TowerCardData d = _data;
            bool unlocked = d.IsUnlocked;
            bool isEvent = d.IsEvent;
            TowerCardVisualConfig.ElementLook element = _config.GetElement(d.Element);

            // Background.
            TowerCardVisualConfig.Palette palette = CurrentPalette();
            Tint(_basePanel, palette.Panel, 1f);
            Tint(_infoStrip, palette.Strip, 0.96f);
            Tint(_blueprintGrid, palette.Glow, _config.BlueprintAlpha);
            Tint(_hexPattern, palette.Glow, _config.BlueprintAlpha * 0.7f);
            Tint(_rarityGlow, palette.Glow, _config.GlowIntensity * (unlocked ? 0.75f : 0.35f));
            Color radial = isEvent ? palette.Glow : element.Color;
            Tint(_radialGlow, radial, _config.GlowIntensity * (unlocked ? 0.8f : 0.35f));
            for (int i = 0; i < _circuitDecor.Length; i++)
            {
                Tint(_circuitDecor[i], palette.Glow, 0.18f);
            }

            ApplyFrameColors();

            // Tower.
            if (_towerPreview != null)
            {
                _towerPreview.sprite = d.Picture;
                _towerPreview.enabled = d.Picture != null;
                bool showcase = isEvent && d.State != TowerCardState.EventExpired;
                float b = unlocked ? 1f : showcase ? _config.EventBrightness : _config.LockedBrightness;
                Color tint = new Color(b, b, b * 1.12f, 1f);
                if (isEvent && !unlocked)
                {
                    tint = new Color(b * 1.04f, b * 0.95f, b * 1.06f, 1f); // a faint event hue, the tower keeps its colours
                }

                _towerPreview.color = tint;
                _towerPreview.rectTransform.anchoredPosition = _towerRestPosition;
            }

            Tint(_platformRing, unlocked ? palette.Glow : palette.Frame, unlocked ? 0.85f : 0.4f);
            Tint(_platformDisc, unlocked ? palette.Glow : palette.Frame, unlocked ? 0.45f : 0.2f);
            Tint(_towerShadow, Color.black, unlocked ? 0.45f : 0.3f);
            if (_scanLine != null)
            {
                _scanLine.gameObject.SetActive(false);
            }

            Tint(_scanLineImage, palette.Glow, _config.ScanLineAlpha);

            // Top badges.
            SetActive(_levelBadge, unlocked);
            if (_levelText != null)
            {
                _levelText.text = d.IsMaxLevel ? "MAX" : "LV. " + Mathf.Max(1, d.Level);
            }

            Tint(_levelBadgeImage, palette.Frame, 1f);
            SetActive(_newBadge, unlocked && d.IsNew);
            SetActive(_upgradeBadge, unlocked && d.CanUpgrade && !d.IsMaxLevel);
            SetActive(_lockBadge, !unlocked);
            if (_lockGlyph != null)
            {
                bool calendar = isEvent;
                _lockGlyph.sprite = calendar ? _calendarSprite : _lockSprite;
                _lockGlyph.color = calendar ? palette.Glow : d.UnlockSource == TowerUnlockSource.Coins
                    ? new Color(1f, 0.8f, 0.3f) : new Color(0.45f, 0.9f, 1f);
            }

            SetActive(_eventBadge, isEvent);
            if (_eventBadgeText != null)
            {
                _eventBadgeText.text = "EVENT";
            }

            // Bottom strip.
            SetActive(_elementBadge, d.ElementIcon != null || element.Icon != null);
            if (_elementIcon != null)
            {
                _elementIcon.sprite = d.ElementIcon != null ? d.ElementIcon : element.Icon;
                _elementIcon.color = unlocked ? Color.white : new Color(0.75f, 0.8f, 0.9f, 1f);
            }

            Tint(_elementRing, element.Color, 1f);
            if (_towerName != null)
            {
                _towerName.gameObject.SetActive(unlocked);
                _towerName.text = string.IsNullOrEmpty(d.DisplayName) ? string.Empty : d.DisplayName.ToUpperInvariant();
            }

            // Locked / event overlay.
            SetActive(_lockedOverlay, !unlocked);
            Tint(_lockDarkOverlay, isEvent ? new Color(0.12f, 0.02f, 0.18f) : new Color(0.02f, 0.07f, 0.16f), _config.LockedOverlayAlpha);
            Tint(_lockedLabelBack, isEvent ? new Color(0.16f, 0.03f, 0.2f) : new Color(0.02f, 0.06f, 0.14f), 0.78f);
            if (_lockedLabel != null)
            {
                _lockedLabel.text = CenterLabel(d);
                _lockedLabel.color = isEvent ? Color.Lerp(palette.Glow, Color.white, 0.45f) : new Color(0.72f, 0.88f, 1f);
            }

            SetActive(_requirementGroup, !unlocked);
            if (_unlockSourceIcon != null)
            {
                Sprite icon = d.UnlockSource == TowerUnlockSource.Coins ? _coinSprite : _config.GetUnlockSource(d.UnlockSource).Icon;
                if (isEvent)
                {
                    icon = _calendarSprite;
                }

                _unlockSourceIcon.sprite = icon;
                _unlockSourceIcon.enabled = icon != null;
            }

            if (_unlockTitle != null)
            {
                _unlockTitle.text = (d.RequirementTitle ?? string.Empty).ToUpperInvariant();
            }

            if (_unlockRequirement != null)
            {
                _unlockRequirement.text = RequirementLine(d);
                _unlockRequirement.color = isEvent ? Color.Lerp(palette.Glow, Color.white, 0.3f)
                    : d.UnlockSource == TowerUnlockSource.Coins ? new Color(1f, 0.85f, 0.35f) : new Color(0.45f, 0.9f, 1f);
            }

            SetActive(_eventOverlay, isEvent);
            Tint(_eventPattern, palette.Glow, d.State == TowerCardState.EventExpired ? 0.05f : 0.12f);

            // Effects.
            if (_selectedGlow != null)
            {
                _selectedGlow.gameObject.SetActive(false);
                _selectedGlow.color = _config.SelectedFrame;
            }

            bool sparkle = SparklesOn();
            for (int i = 0; i < _sparkles.Length; i++)
            {
                if (_sparkles[i] != null)
                {
                    _sparkles[i].gameObject.SetActive(sparkle);
                    _sparkles[i].color = new Color(Mathf.Lerp(palette.Glow.r, 1f, 0.5f), Mathf.Lerp(palette.Glow.g, 1f, 0.5f),
                        Mathf.Lerp(palette.Glow.b, 1f, 0.5f), 0f);
                }
            }
        }

        private void ApplyFrameColors()
        {
            if (_data == null)
            {
                return;
            }

            TowerCardVisualConfig.Palette palette = CurrentPalette();
            Color frame = _selected ? Color.Lerp(palette.Frame, _config.SelectedFrame, 0.65f) : palette.Frame;
            Color light = _selected ? _config.SelectedFrame : palette.Glow;
            Tint(_frameBase, frame, 1f);
            Tint(_frameLight, light, _data.IsUnlocked || _data.IsEvent ? 0.9f : 0.45f);
            for (int i = 0; i < _corners.Length; i++)
            {
                Tint(_corners[i], Color.Lerp(light, Color.white, 0.35f), _data.IsUnlocked || _data.IsEvent ? 0.95f : 0.5f);
            }
        }

        private TowerCardVisualConfig.Palette CurrentPalette()
        {
            if (_data.IsEvent)
            {
                return _config.Event;
            }

            return _data.IsUnlocked ? _config.GetPalette(_data.Rarity) : Blend(_config.GetPalette(_data.Rarity), _config.Locked, 0.7f);
        }

        private static TowerCardVisualConfig.Palette Blend(TowerCardVisualConfig.Palette a, TowerCardVisualConfig.Palette b, float t)
        {
            return new TowerCardVisualConfig.Palette
            {
                Frame = Color.Lerp(a.Frame, b.Frame, t),
                Glow = Color.Lerp(a.Glow, b.Glow, t),
                Panel = Color.Lerp(a.Panel, b.Panel, t),
                Strip = Color.Lerp(a.Strip, b.Strip, t),
            };
        }

        private static string CenterLabel(TowerCardData d)
        {
            switch (d.State)
            {
                case TowerCardState.EventActive: return "TIME LIMITED";
                case TowerCardState.ComingSoon: return "COMING SOON";
                case TowerCardState.EventExpired: return "EVENT ENDED";
                case TowerCardState.EventLocked: return "EVENT LOCKED";
                default: return "LOCKED";
            }
        }

        private static string RequirementLine(TowerCardData d)
        {
            switch (d.State)
            {
                case TowerCardState.EventActive:
                case TowerCardState.ComingSoon:
                case TowerCardState.EventExpired:
                case TowerCardState.EventLocked:
                    return "EVENT ONLY"; // the state itself is on the chip under the tower
                default: return (d.RequirementValue ?? string.Empty).ToUpperInvariant();
            }
        }

        private bool SparklesOn()
        {
            if (_data.IsEvent)
            {
                return _data.State != TowerCardState.EventExpired;
            }

            return _data.IsUnlocked && _data.Rarity >= TowerRarity.Epic;
        }

        private bool ScanOn()
        {
            return _selected || (_data.IsUnlocked && _data.Rarity >= TowerRarity.Epic);
        }

        // ------------------------------------------------------------------ ambient animation

        private void StartAmbient()
        {
            if (_data == null || _config == null)
            {
                return;
            }

            if (_platformRing != null && _config.RingDegreesPerSecond > 0f)
            {
                Transform ring = _platformRing.transform;
                ring.localRotation = Quaternion.identity;
                _ringTween = ring.DOLocalRotate(new Vector3(0f, 0f, -360f), 360f / _config.RingDegreesPerSecond, RotateMode.LocalAxisAdd)
                    .SetEase(Ease.Linear).SetLoops(-1, LoopType.Restart).SetUpdate(true).SetLink(gameObject);
            }

            if (_upgradeBadge != null && _upgradeBadge.activeSelf)
            {
                Transform badge = _upgradeBadge.transform;
                badge.localScale = Vector3.one;
                _upgradeTween = badge.DOScale(1.08f, _config.UpgradePulsePeriod * 0.5f).SetEase(Ease.InOutSine)
                    .SetLoops(-1, LoopType.Yoyo).SetUpdate(true).SetLink(gameObject);
            }

            if (_newBadge != null && _newBadge.activeSelf)
            {
                Transform badge = _newBadge.transform;
                badge.localScale = Vector3.one;
                _newTween = badge.DOScale(1.12f, 0.45f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true).SetLink(gameObject);
                FlashGlow(3);
            }
            else if (_data.IsUnlocked && _data.Rarity == TowerRarity.Legendary && _frameLight != null)
            {
                float baseAlpha = _frameLight.color.a;
                _pulseTween = DOTween.To(() => _frameLight.color.a, a => SetAlpha(_frameLight, a), baseAlpha * 0.45f,
                    _config.LegendaryPulsePeriod * 0.5f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true).SetLink(gameObject);
            }

            if (SparklesOn())
            {
                StartSparkles();
            }

            RestartScanAndFloat();
        }

        private void FlashGlow(int times)
        {
            if (_rarityGlow == null)
            {
                return;
            }

            float rest = _rarityGlow.color.a;
            _pulseTween = DOTween.To(() => _rarityGlow.color.a, a => SetAlpha(_rarityGlow, a), 1f, 0.22f)
                .SetEase(Ease.OutQuad).SetLoops(times * 2, LoopType.Yoyo).SetUpdate(true).SetLink(gameObject)
                .OnComplete(() => SetAlpha(_rarityGlow, rest));
        }

        private void StartSparkles()
        {
            _sparkleSequence = DOTween.Sequence().SetUpdate(true).SetLink(gameObject).SetLoops(-1, LoopType.Restart);
            float step = 0.7f;
            for (int i = 0; i < _sparkles.Length; i++)
            {
                Image sparkle = _sparkles[i];
                if (sparkle == null)
                {
                    continue;
                }

                Transform t = sparkle.transform;
                t.localScale = Vector3.one * 0.4f;
                float at = i * step;
                _sparkleSequence.Insert(at, DOTween.To(() => sparkle.color.a, a => SetAlpha(sparkle, a), 0.9f, 0.35f));
                _sparkleSequence.Insert(at, t.DOScale(1f, 0.35f).SetEase(Ease.OutBack));
                _sparkleSequence.Insert(at + 0.35f, DOTween.To(() => sparkle.color.a, a => SetAlpha(sparkle, a), 0f, 0.45f));
                _sparkleSequence.Insert(at + 0.35f, t.DOScale(0.4f, 0.45f));
            }

            _sparkleSequence.AppendInterval(0.6f);
        }

        private void RestartScanAndFloat()
        {
            _scanTween?.Kill();
            _floatTween?.Kill();
            if (_data == null)
            {
                return;
            }

            if (_scanLine != null)
            {
                bool scan = ScanOn();
                _scanLine.gameObject.SetActive(scan);
                if (scan)
                {
                    var area = (RectTransform)_scanLine.parent;
                    float half = area.rect.height * 0.5f;
                    _scanLine.anchoredPosition = new Vector2(0f, -half);
                    _scanTween = DOTween.To(() => _scanLine.anchoredPosition.y, y => _scanLine.anchoredPosition = new Vector2(0f, y), half,
                        _config.ScanDuration).SetEase(Ease.Linear).SetLoops(-1, LoopType.Restart).SetUpdate(true).SetLink(gameObject);
                }
            }

            if (_towerPreview != null)
            {
                RectTransform tower = _towerPreview.rectTransform;
                tower.anchoredPosition = _towerRestPosition;
                if (_selected)
                {
                    _floatTween = DOTween.To(() => tower.anchoredPosition.y, y => tower.anchoredPosition = new Vector2(_towerRestPosition.x, y),
                        _towerRestPosition.y + 6f, 0.9f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true).SetLink(gameObject);
                }
            }
        }

        private void KillAll()
        {
            _ringTween?.Kill();
            _upgradeTween?.Kill();
            _newTween?.Kill();
            _scanTween?.Kill();
            _pulseTween?.Kill();
            _floatTween?.Kill();
            _scaleTween?.Kill();
            _shakeTween?.Kill();
            _sparkleSequence?.Kill();
            _ringTween = _upgradeTween = _newTween = _scanTween = _pulseTween = _floatTween = _scaleTween = _shakeTween = null;
            _sparkleSequence = null;
            if (_upgradeBadge != null)
            {
                _upgradeBadge.transform.localScale = Vector3.one;
            }

            if (_newBadge != null)
            {
                _newBadge.transform.localScale = Vector3.one;
            }
        }

        // ------------------------------------------------------------------ input

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_content == null || _data == null)
            {
                return;
            }

            _pressed = true;
            _scaleTween?.Kill();
            _scaleTween = _content.DOScale(0.96f * (_selected ? SelectedScale : 1f), _config.PressDuration * 0.5f)
                .SetEase(Ease.OutQuad).SetUpdate(true).SetLink(gameObject);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (!_pressed || _content == null)
            {
                return;
            }

            _pressed = false;
            float rest = _selected ? SelectedScale : 1f;
            _scaleTween?.Kill();
            _scaleTween = DOTween.Sequence().SetUpdate(true).SetLink(gameObject)
                .Append(_content.DOScale(1.03f * rest, _config.PressDuration * 0.5f).SetEase(Ease.OutQuad))
                .Append(_content.DOScale(rest, _config.PressDuration * 0.5f).SetEase(Ease.InOutQuad));
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (_data != null && !eventData.dragging)
            {
                Clicked?.Invoke(this, _data);
            }
        }

        // ------------------------------------------------------------------ helpers

        private void FitToCell()
        {
            if (_fit == null)
            {
                return;
            }

            Rect cell = ((RectTransform)transform).rect;
            if (cell.width <= 1f || cell.height <= 1f)
            {
                return;
            }

            float scale = Mathf.Min(cell.width / DesignSize.x, cell.height / DesignSize.y);
            _fit.localScale = new Vector3(scale, scale, 1f);
        }

        private void CacheTowerRest()
        {
            if (!_towerRestCached && _towerPreview != null)
            {
                _towerRestPosition = _towerPreview.rectTransform.anchoredPosition;
                _towerRestCached = true;
            }
        }

        private static void Tint(Image image, Color color, float alpha)
        {
            if (image != null)
            {
                color.a = alpha;
                image.color = color;
            }
        }

        private static void SetAlpha(Image image, float alpha)
        {
            Color c = image.color;
            c.a = alpha;
            image.color = c;
        }

        private static void SetActive(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active)
            {
                go.SetActive(active);
            }
        }

#if UNITY_EDITOR
        /// <summary>Editor preview (TowerCardViewEditor): shows a sample state without Play mode. Not in builds.</summary>
        public void EditorPreview(TowerCardData data, bool selected)
        {
            _data = data;
            _selected = false;
            _towerRestCached = false;
            CacheTowerRest();
            FitToCell();
            ApplyLook();
            _selected = selected;
            ApplyFrameColors();
            if (_selectedGlow != null)
            {
                _selectedGlow.gameObject.SetActive(selected);
            }

            if (_content != null)
            {
                _content.localScale = Vector3.one * (selected ? SelectedScale : 1f);
            }

            if (_scanLine != null)
            {
                _scanLine.gameObject.SetActive(ScanOn());
            }

            for (int i = 0; i < _sparkles.Length; i++)
            {
                if (_sparkles[i] != null && _sparkles[i].gameObject.activeSelf)
                {
                    SetAlpha(_sparkles[i], 0.85f);
                }
            }
        }
#endif
    }
}
