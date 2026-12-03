using System;
using AlienDefense.Leaderboards;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AlienDefense.UI.Leaderboard
{
    /// <summary>SEASON tab body (built by GalacticMenuBuilder.Rankings): the season hero (emblem, title, status pill,
    /// one message line) and the SEASON RANKS gallery - a horizontal snap-to-centre carousel of the seven tier badges
    /// with a detail panel for the selected tier. Pure view: SeasonScreenModel decides every text.
    ///
    /// Motion (unscaled time, no per-frame allocations, only while the page is visible): entrance (hero fade, ring
    /// light-up, cards one by one, a single light sweep over the selected card), selection (scale + glow + detail
    /// crossfade), idle accents only on the top tiers (Diamond shimmer, Elite energy ring, Legend breathing glow).
    /// ReducedMotion: final states at once, nothing loops, no bounce.
    ///
    /// Lives on the carousel ScrollRect's GameObject so it receives the drag events used for snapping.</summary>
    public sealed class SeasonTierGalleryView : MonoBehaviour, IBeginDragHandler, IEndDragHandler
    {
        [Serializable]
        public struct Card
        {
            public RectTransform Root;
            public Button Button;
            public Image Background;
            public Image Icon;
            public Image Glow;
            public TMP_Text Name;
            public GameObject YouTag;
            public Image Accent;
        }

        [Header("Hero")]
        [SerializeField] private CanvasGroup _heroGroup;
        [SerializeField] private RectTransform _heroRing;
        [SerializeField] private Image _heroRingImage;
        [SerializeField] private RectTransform _heroRays;
        [SerializeField] private Image _heroEmblem;
        [SerializeField] private TMP_Text _heroTitle;
        [SerializeField] private TMP_Text _heroStatus;
        [SerializeField] private Image _heroStatusDot;
        [SerializeField] private TMP_Text _heroMessage;
        [Tooltip("Hero art for an upcoming season (the schedule is known). Other states keep the season emblem. Optional.")]
        [SerializeField] private Sprite _heroArtUpcoming;
        [Tooltip("Small status icon drawn instead of the dot: hourglass for time-bound states, alert for offline / unavailable. Optional.")]
        [SerializeField] private Image _heroStatusIcon;
        [SerializeField] private Sprite _statusCountdown;
        [SerializeField] private Sprite _statusAlert;

        [Header("Carousel")]
        [SerializeField] private ScrollRect _scroll;
        [SerializeField] private RectTransform _content;
        [SerializeField] private Card[] _cards = Array.Empty<Card>();
        [SerializeField] private Sprite _cardIdle;
        [SerializeField] private Sprite _cardSelected;
        [Tooltip("Keep the strip inside the viewport: the first / last rank sits at the edge instead of the centre (no empty half-viewport).")]
        [SerializeField] private bool _clampToEdges = true;
        [SerializeField] private RectTransform _sweep;

        [Header("Detail")]
        [SerializeField] private CanvasGroup _detailGroup;
        [SerializeField] private Image _detailIcon;
        [SerializeField] private TMP_Text _detailName;
        [SerializeField] private TMP_Text _detailRequirement;
        [SerializeField] private TMP_Text _detailState;
        [Tooltip("Icon before the detail state line: reached / locked / not earned yet. Optional.")]
        [SerializeField] private Image _detailStateIcon;
        [SerializeField] private Sprite _stateReached;
        [SerializeField] private Sprite _stateLocked;
        [SerializeField] private Sprite _stateNotEarned;
        [SerializeField] private TMP_Text _sectionTitle;

        [Tooltip("Badge per tier, index = (int)SeasonRankTier (0 = unranked, unused).")]
        [SerializeField] private Sprite[] _tierIcons = Array.Empty<Sprite>();

        private static readonly Color[] TierColors =
        {
            new Color(0.72f, 0.84f, 0.91f, 1f), // unranked
            new Color(0.81f, 0.53f, 0.34f, 1f), // bronze  #CF8857
            new Color(0.78f, 0.85f, 0.92f, 1f), // silver  #C6D8EB
            new Color(1f, 0.79f, 0.32f, 1f),    // gold    #FFCA52
            new Color(0.66f, 0.94f, 1f, 1f),    // platinum #A8F0FF
            new Color(0.18f, 0.87f, 1f, 1f),    // diamond #2DDFFF
            new Color(0.65f, 0.46f, 1f, 1f),    // elite   #A576FF
            new Color(0.4f, 0.95f, 0.63f, 1f),  // legend  #66F1A1
        };

        private SeasonTierCardModel[] _models = Array.Empty<SeasonTierCardModel>();
        private int _selected;
        private bool _dragging;
        private float _targetX;
        private bool _snapping;
        private float _entrance = -1f;
        private float _detailFade = 1f;
        private float _idle;
        private float _sweepT = -1f;
        private bool _hasStanding;

        public event Action<int> SelectionChanged;

        private bool _reducedMotion;

        public bool ReducedMotion
        {
            get => _reducedMotion;
            set
            {
                if (_reducedMotion == value) return;
                _reducedMotion = value;
                if (value)
                {
                    _sweepT = -1f;
                    _detailFade = 1f;
                    if (_detailGroup != null) _detailGroup.alpha = 1f;
                    FinishEntrance();
                }
            }
        }

        public int Selected => _selected;
        public int CardCount => _cards.Length;
        public static Color TierColor(SeasonRankTier tier) => TierColors[Mathf.Clamp((int)tier, 0, TierColors.Length - 1)];

        private void Awake()
        {
            for (int i = 0; i < _cards.Length; i++)
            {
                int index = i;
                if (_cards[i].Button != null) _cards[i].Button.onClick.AddListener(() => Select(index, true));
            }

            if (_scroll != null) _scroll.inertia = false; // the view snaps itself
        }

        private void OnDisable()
        {
            _dragging = false;
            _snapping = false;
        }

        // ------------------------------------------------------------------ data

        public void SetHero(SeasonHeroModel hero)
        {
            if (_heroTitle != null) _heroTitle.text = hero.Title;
            if (_heroStatus != null)
            {
                _heroStatus.text = hero.Status;
                _heroStatus.color = hero.Warning ? new Color(1f, 0.79f, 0.32f, 1f) : hero.Live ? new Color(0.4f, 0.95f, 0.63f, 1f) : new Color(0.66f, 0.94f, 1f, 1f);
            }

            if (_heroStatusDot != null) _heroStatusDot.color = _heroStatus != null ? _heroStatus.color : Color.white;
            if (_heroMessage != null) _heroMessage.text = hero.Message;
            BindHeroArt(hero.State);
        }

        private Sprite _heroArtDefault;

        /// <summary>Presentation only: the emblem (or the calendar for an upcoming season) and a status icon chosen from the
        /// real season state. Nothing is invented - no countdown or standing is shown that the state does not carry.</summary>
        private void BindHeroArt(SeasonScreenState state)
        {
            if (_heroEmblem != null)
            {
                if (_heroArtDefault == null) _heroArtDefault = _heroEmblem.sprite;
                _heroEmblem.sprite = state == SeasonScreenState.Upcoming && _heroArtUpcoming != null ? _heroArtUpcoming : _heroArtDefault;
            }

            Sprite icon = HeroStatusIcon(state);
            if (_heroStatusIcon != null)
            {
                _heroStatusIcon.sprite = icon;
                _heroStatusIcon.gameObject.SetActive(icon != null);
            }

            if (_heroStatusDot != null) _heroStatusDot.enabled = icon == null || _heroStatusIcon == null;
        }

        public Sprite HeroStatusIcon(SeasonScreenState state)
        {
            switch (state)
            {
                case SeasonScreenState.Upcoming:
                case SeasonScreenState.Closing:
                case SeasonScreenState.Finalizing:
                    return _statusCountdown;
                case SeasonScreenState.Offline:
                case SeasonScreenState.Unavailable:
                    return _statusAlert;
                default:
                    return null; // ComingSoon / Active / Archived keep the coloured dot
            }
        }

        public void SetSectionTitle(string text)
        {
            if (_sectionTitle != null) _sectionTitle.text = text;
        }

        /// <summary>Binds the seven tier cards. Keeps the current selection unless the player's tier changed.</summary>
        public void SetTiers(SeasonTierCardModel[] cards, bool playEntrance)
        {
            _models = cards ?? Array.Empty<SeasonTierCardModel>();
            _hasStanding = false;
            for (int i = 0; i < _models.Length; i++) _hasStanding |= _models[i].Reached || _models[i].Current;
            for (int i = 0; i < _cards.Length; i++)
            {
                Card c = _cards[i];
                bool has = i < _models.Length;
                if (c.Root != null) c.Root.gameObject.SetActive(has);
                if (!has) continue;
                SeasonTierCardModel m = _models[i];
                if (c.Icon != null)
                {
                    c.Icon.sprite = IconFor(m.Tier);
                    // locked only when the player really has a standing below this tier
                    c.Icon.color = _hasStanding && !m.Reached ? new Color(0.55f, 0.6f, 0.68f, 0.85f) : Color.white;
                }

                if (c.Name != null) c.Name.text = m.ShortName;
                if (c.YouTag != null) c.YouTag.SetActive(m.Current);
                if (c.Glow != null) c.Glow.color = WithAlpha(TierColor(m.Tier), 0f);
            }

            int initial = SeasonScreenModel.InitialSelection(_models);
            Select(initial, false);
            JumpTo(initial);
            if (playEntrance && !ReducedMotion) _entrance = 0f;
            else FinishEntrance();
        }

        public Sprite IconFor(SeasonRankTier tier)
        {
            int i = (int)tier;
            return i >= 0 && i < _tierIcons.Length ? _tierIcons[i] : null;
        }

        public void Select(int index, bool animate)
        {
            if (_cards.Length == 0) return;
            index = Mathf.Clamp(index, 0, Mathf.Max(0, Mathf.Min(_cards.Length, _models.Length) - 1));
            bool changed = index != _selected;
            _selected = index;
            for (int i = 0; i < _cards.Length; i++)
            {
                Card c = _cards[i];
                bool on = i == index;
                if (c.Background != null && _cardIdle != null && _cardSelected != null) c.Background.sprite = on ? _cardSelected : _cardIdle;
                if (c.Name != null) c.Name.color = on ? Color.white : new Color(0.72f, 0.84f, 0.91f, 1f);
                if (ReducedMotion || !animate)
                {
                    if (c.Root != null) c.Root.localScale = Vector3.one * (on ? 1.08f : 0.94f);
                    if (c.Glow != null && i < _models.Length) c.Glow.color = WithAlpha(TierColor(_models[i].Tier), on ? 0.55f : 0f);
                }
            }

            BindDetail();
            if (animate && !ReducedMotion)
            {
                if (changed) _detailFade = 0f;
                _sweepT = 0f;
            }
            else
            {
                _detailFade = 1f;
                if (_detailGroup != null) _detailGroup.alpha = 1f;
            }

            if (animate) SnapTo(index);
            if (changed) SelectionChanged?.Invoke(index);
        }

        private void BindDetail()
        {
            if (_selected >= _models.Length) return;
            SeasonTierCardModel m = _models[_selected];
            Color color = TierColor(m.Tier);
            if (_detailIcon != null)
            {
                Sprite badge = IconFor(m.Tier);
                _detailIcon.sprite = badge;
                _detailIcon.enabled = badge != null; // an unknown tier shows no badge rather than a blank square or another rank
                _detailIcon.color = Color.white;     // official art is never tinted here
            }

            if (_detailName != null)
            {
                _detailName.text = m.FullName;
                _detailName.color = color;
            }

            if (_detailRequirement != null) _detailRequirement.text = m.Requirement;
            if (_detailState != null)
            {
                _detailState.text = m.Current ? "YOUR CURRENT TIER" : m.Reached ? "REACHED THIS SEASON" : _hasStanding ? "LOCKED" : "COUNTS WHILE A SEASON IS ACTIVE";
                _detailState.color = m.Current || m.Reached ? new Color(0.4f, 0.95f, 0.63f, 1f) : new Color(0.72f, 0.84f, 0.91f, 1f);
            }

            if (_detailStateIcon != null)
            {
                Sprite stateIcon = StateIconFor(m);
                _detailStateIcon.sprite = stateIcon;
                _detailStateIcon.gameObject.SetActive(stateIcon != null);
            }
        }

        /// <summary>Detail state icon for a card model: reached / current = check, below the standing = lock, no standing = not earned yet.</summary>
        public Sprite StateIconFor(SeasonTierCardModel m) => m.Current || m.Reached ? _stateReached : _hasStanding ? _stateLocked : _stateNotEarned;

        // ------------------------------------------------------------------ snapping

        public void OnBeginDrag(PointerEventData eventData)
        {
            _dragging = true;
            _snapping = false;
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            _dragging = false;
            int nearest = NearestToCentre();
            Select(nearest, true);
        }

        private int NearestToCentre()
        {
            if (_content == null || _scroll == null || _scroll.viewport == null) return _selected;
            float centre = _scroll.viewport.rect.width * 0.5f - _content.anchoredPosition.x;
            int best = _selected;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < _cards.Length && i < _models.Length; i++)
            {
                if (_cards[i].Root == null) continue;
                float d = Mathf.Abs(_cards[i].Root.anchoredPosition.x - centre);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = i;
                }
            }

            return best;
        }

        private float ContentXFor(int index)
        {
            if (_scroll == null || _scroll.viewport == null || index < 0 || index >= _cards.Length || _cards[index].Root == null) return 0f;
            float x = _scroll.viewport.rect.width * 0.5f - _cards[index].Root.anchoredPosition.x;
            if (_clampToEdges && _content != null)
            {
                float min = Mathf.Min(0f, _scroll.viewport.rect.width - _content.rect.width);
                x = Mathf.Clamp(x, min, 0f); // selected card stays visible; no blank space before the first / after the last
            }

            return x;
        }

        private void SnapTo(int index)
        {
            _targetX = ContentXFor(index);
            if (ReducedMotion) JumpTo(index);
            else _snapping = true;
        }

        private void JumpTo(int index)
        {
            if (_content == null) return;
            if (_scroll != null) _scroll.StopMovement();
            _content.anchoredPosition = new Vector2(ContentXFor(index), _content.anchoredPosition.y);
            _snapping = false;
        }

        // ------------------------------------------------------------------ motion

        private void FinishEntrance()
        {
            _entrance = -1f;
            if (_heroGroup != null) _heroGroup.alpha = 1f;
            if (_heroRing != null) _heroRing.localScale = Vector3.one;
            if (_heroRingImage != null) _heroRingImage.color = WithAlpha(_heroRingImage.color, 0.75f);
            for (int i = 0; i < _cards.Length; i++)
            {
                if (_cards[i].Root == null) continue;
                bool on = i == _selected;
                _cards[i].Root.localScale = Vector3.one * (on ? 1.08f : 0.94f);
                if (_cards[i].Glow != null && i < _models.Length) _cards[i].Glow.color = WithAlpha(TierColor(_models[i].Tier), on ? 0.55f : 0f);
                if (_cards[i].Accent != null && ReducedMotion && i < _models.Length)
                {
                    // still frame: static rim for Elite / Legend, no shimmer streak
                    _cards[i].Accent.color = WithAlpha(_cards[i].Accent.color, _models[i].Tier == SeasonRankTier.Diamond ? 0f : 0.45f);
                    _cards[i].Accent.rectTransform.localRotation = Quaternion.identity;
                }
            }

            if (_sweep != null) _sweep.gameObject.SetActive(false);
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (_snapping && !_dragging && _content != null)
            {
                Vector2 p = _content.anchoredPosition;
                p.x = Mathf.Lerp(p.x, _targetX, 1f - Mathf.Exp(-14f * dt));
                if (Mathf.Abs(p.x - _targetX) < 0.5f)
                {
                    p.x = _targetX;
                    _snapping = false;
                }

                _content.anchoredPosition = p;
            }

            if (_entrance >= 0f)
            {
                _entrance += dt;
                float t = _entrance;
                if (_heroGroup != null) _heroGroup.alpha = Ease(Clamp01((t - 0f) / 0.3f));
                float ring = Ease(Clamp01((t - 0.1f) / 0.45f));
                if (_heroRing != null) _heroRing.localScale = Vector3.one * Mathf.Lerp(0.78f, 1f, ring);
                if (_heroRingImage != null) _heroRingImage.color = WithAlpha(_heroRingImage.color, 0.75f * ring);
                for (int i = 0; i < _cards.Length; i++)
                {
                    if (_cards[i].Root == null) continue;
                    float local = Clamp01((t - 0.2f - i * 0.06f) / 0.28f);
                    float target = i == _selected ? 1.08f : 0.94f;
                    _cards[i].Root.localScale = Vector3.one * Mathf.LerpUnclamped(0.6f, target, Back(local));
                    if (_cards[i].Glow != null && i < _models.Length)
                        _cards[i].Glow.color = WithAlpha(TierColor(_models[i].Tier), i == _selected ? 0.55f * local : 0f);
                }

                if (t > 0.2f + _cards.Length * 0.06f + 0.3f)
                {
                    FinishEntrance();
                    _sweepT = 0f; // one light sweep over the selected card
                }
            }
            else if (!ReducedMotion)
            {
                // selection scale / glow ease
                for (int i = 0; i < _cards.Length; i++)
                {
                    if (_cards[i].Root == null) continue;
                    bool on = i == _selected;
                    float target = on ? 1.08f : 0.94f;
                    float s = Mathf.Lerp(_cards[i].Root.localScale.x, target, 1f - Mathf.Exp(-12f * dt));
                    _cards[i].Root.localScale = new Vector3(s, s, 1f);
                    if (_cards[i].Glow != null && i < _models.Length)
                    {
                        Color g = _cards[i].Glow.color;
                        float a = Mathf.Lerp(g.a, on ? 0.55f : 0f, 1f - Mathf.Exp(-10f * dt));
                        _cards[i].Glow.color = WithAlpha(TierColor(_models[i].Tier), a);
                    }
                }
            }

            if (_detailFade < 1f)
            {
                _detailFade = Mathf.Min(1f, _detailFade + dt / 0.22f);
                if (_detailGroup != null) _detailGroup.alpha = Ease(_detailFade);
            }

            if (_sweepT >= 0f && _sweep != null)
            {
                _sweepT += dt;
                float k = Clamp01(_sweepT / 0.6f);
                RectTransform host = _selected < _cards.Length ? _cards[_selected].Root : null;
                if (host != null && _sweep.parent != host) _sweep.SetParent(host, false);
                _sweep.gameObject.SetActive(k < 1f && !ReducedMotion);
                _sweep.anchoredPosition = new Vector2(Mathf.Lerp(-130f, 130f, k), 0f);
                if (k >= 1f) _sweepT = -1f;
            }

            if (ReducedMotion) return;
            _idle += dt;
            if (_heroRing != null && _entrance < 0f) _heroRing.localRotation = Quaternion.Euler(0f, 0f, -_idle * 10f);
            if (_heroRays != null) _heroRays.localRotation = Quaternion.Euler(0f, 0f, _idle * 6f);

            // idle accents: top tiers only, gentle
            for (int i = 0; i < _cards.Length && i < _models.Length; i++)
            {
                Image accent = _cards[i].Accent;
                if (accent == null) continue;
                switch (_models[i].Tier)
                {
                    case SeasonRankTier.Diamond: // occasional shimmer
                        float cycle = Mathf.Repeat(_idle, 3.6f);
                        accent.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-90f, 90f, Clamp01(cycle / 0.7f)), 10f);
                        accent.color = WithAlpha(accent.color, cycle < 0.7f ? 0.8f * Mathf.Sin(cycle / 0.7f * Mathf.PI) : 0f);
                        break;
                    case SeasonRankTier.GalacticElite: // energy trace
                        accent.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -_idle * 60f);
                        accent.color = WithAlpha(accent.color, 0.55f);
                        break;
                    case SeasonRankTier.CosmicLegend: // breathing glow
                        accent.color = WithAlpha(accent.color, 0.25f + 0.25f * (0.5f + 0.5f * Mathf.Sin(_idle * 2.2f)));
                        break;
                }
            }
        }

        private static float Clamp01(float x) => x < 0f ? 0f : x > 1f ? 1f : x;
        private static float Ease(float x) => 1f - (1f - x) * (1f - x) * (1f - x);

        private static float Back(float x)
        {
            const float c1 = 1.4f, c3 = c1 + 1f;
            return x >= 1f ? 1f : 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
        }

        private static Color WithAlpha(Color c, float a)
        {
            c.a = a;
            return c;
        }
    }
}
