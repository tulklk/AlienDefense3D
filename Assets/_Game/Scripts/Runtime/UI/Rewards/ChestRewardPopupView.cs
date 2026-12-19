using System;
using System.Collections.Generic;
using AlienDefense.Meta;
using AlienDefense.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Rewards
{
    /// <summary>Premium chest-opening reward reveal (full-screen, own top canvas). Purely visual: it shows rewards that
    /// were ALREADY granted by the reward service - opening, skipping or collecting never grants anything.
    ///
    /// Timeline (unscaled time, so it also runs at timeScale 0):
    ///   0.00-0.20 dim fades in            0.10-0.50 chest flies up, 0.65 -> 1.1 -> 1.0
    ///   0.50-0.95 charge: glow, shake, ring, rising motes      0.95 open: lid sprite, flash, burst
    ///   1.05-1.40 chest moves above the panel                   1.10-1.45 panel pops in
    ///   1.30+     cards reveal one by one (pop, glow, counter)  then light sweep + COLLECT button
    /// Tapping the screen while revealing skips to the final state. COLLECT plays the close and raises Closed.
    /// One Update drives everything (cards, sparkles); nothing allocates per frame.</summary>
    public sealed class ChestRewardPopupView : MonoBehaviour
    {
        /// <summary>Raised when the reveal opens (chest / reward fanfare).</summary>
        public event Action Shown;

        private enum State { Hidden, Revealing, Ready, Closing }

        [Header("Root")]
        [SerializeField] private CanvasGroup _dimGroup;
        [SerializeField] private Button _skipButton;
        [SerializeField, Tooltip("Tap on the panel body while revealing also skips.")] private Button _panelTapButton;
        [SerializeField] private RectTransform _content;

        [Header("Chest stage")]
        [SerializeField] private RectTransform _stage;
        [SerializeField, Tooltip("Rays / ring / glow layer drawn behind the panel; follows _stage.")] private RectTransform _stageBack;
        [SerializeField] private Image _rays;
        [SerializeField] private Image _rays2;
        [SerializeField] private Image _ring;
        [SerializeField] private Image _chestGlow;
        [SerializeField] private RectTransform _chestBody;
        [SerializeField] private Image _chest;
        [SerializeField] private Image _flash;
        [SerializeField] private Image[] _sparkles = Array.Empty<Image>();
        [SerializeField] private Image[] _hexes = Array.Empty<Image>();

        [Header("Panel")]
        [SerializeField] private RectTransform _panel;
        [SerializeField] private CanvasGroup _panelGroup;
        [SerializeField] private Image _header;
        [SerializeField] private TMP_Text _title;
        [SerializeField] private TMP_Text _subtitle;
        [SerializeField] private RectTransform _shine;
        [SerializeField] private ScrollRect _scroll;
        [SerializeField] private RectTransform _viewport;
        [SerializeField] private RectTransform _cardsContent;
        [SerializeField] private RewardCardView _cardTemplate;
        [SerializeField] private Button _collectButton;
        [SerializeField] private CanvasGroup _collectGroup;

        [Header("Art")]
        [SerializeField] private Sprite _chestClosed;
        [SerializeField] private Sprite _chestOpen;

        private Sprite ClosedSprite => _theme != null && _theme.ChestClosed != null ? _theme.ChestClosed : _chestClosed;
        private Sprite OpenSprite => _theme != null && _theme.ChestOpen != null ? _theme.ChestOpen : _chestOpen;
        [SerializeField] private Sprite[] _rarityFrames = new Sprite[5];
        [SerializeField] private Sprite _currencyFrame;
        [SerializeField] private ChestRewardTheme _clearTheme = new ChestRewardTheme();
        [SerializeField] private ChestRewardTheme _hp50Theme = new ChestRewardTheme();
        [SerializeField] private ChestRewardTheme _perfectTheme = new ChestRewardTheme();

        [Header("Data (icons only)")]
        [SerializeField] private MetaItemCatalog _itemCatalog;
        [SerializeField] private Sprite _coinsIcon;
        [SerializeField] private Sprite _gemsIcon;

        [Header("Behaviour")]
        [SerializeField, Tooltip("After the reveal finished, a tap outside the panel also collects.")]
        private bool _tapOutsideToCollect;

        [Header("Audio hooks (optional, empty = silent)")]
        [SerializeField] private AudioSource _audio;
        [SerializeField] private AudioClip _openClip;
        [SerializeField] private AudioClip _chargeClip;
        [SerializeField] private AudioClip _burstClip;
        [SerializeField] private AudioClip _cardClip;
        [SerializeField] private AudioClip _rareCardClip;
        [SerializeField] private AudioClip _collectClip;
        [SerializeField] private AudioClip _closeClip;

        // timeline (seconds)
        private const float TDim = 0.2f, TEnter0 = 0.1f, TEnter1 = 0.5f, TOpen = 0.95f, TMove0 = 1.05f, TMove1 = 1.4f;
        private const float TPanel0 = 1.1f, TPanel1 = 1.45f, TCards = 1.3f, CardTime = 0.8f, ShineTime = 0.45f, ButtonTime = 0.3f;
        private const float CloseTime = 0.3f;
        private const float CardSpacing = 22f;

        private static readonly Color[] RarityGlow =
        {
            new Color(0.35f, 0.62f, 1f), new Color(0.4f, 1f, 0.5f), new Color(0.3f, 0.92f, 1f),
            new Color(0.78f, 0.42f, 1f), new Color(1f, 0.8f, 0.25f),
        };

        private struct Mote
        {
            public Vector2 Pos, Vel;
            public float Age, Life, Size, Spin;
            public bool Alive;
        }

        public event Action Closed;

        private readonly List<RewardCardView> _cards = new List<RewardCardView>();
        private readonly List<RewardRevealEntry> _entries = new List<RewardRevealEntry>(8);
        private readonly List<int> _cueRarity = new List<int>(8);
        private Mote[] _motes = Array.Empty<Mote>();
        private SettingsService _settings;
        private ChestRewardTheme _theme;
        private State _state = State.Hidden;
        private float _t, _closeT, _cardsEnd, _spawnClock, _raysAngle;
        private int _cardCount, _cuesPlayed, _cardCuesPlayed;
        private bool _burstDone;
        private Vector2 _chestIntroPos, _chestFinalPos;
        private float _panelTopY;

        public bool IsOpen => _state != State.Hidden;

        private void Awake()
        {
            if (_skipButton != null) _skipButton.onClick.AddListener(HandleBackdropTap);
            if (_panelTapButton != null) _panelTapButton.onClick.AddListener(HandlePanelTap);
            if (_collectButton != null) _collectButton.onClick.AddListener(HandleCollect);
            if (_cardTemplate != null) _cardTemplate.gameObject.SetActive(false);
            _motes = new Mote[_sparkles.Length];
        }

        public void Configure(MetaItemCatalog catalog, Sprite coins, Sprite gems, SettingsService settings)
        {
            if (catalog != null) _itemCatalog = catalog;
            if (coins != null) _coinsIcon = coins;
            if (gems != null) _gemsIcon = gems;
            _settings = settings;
        }

        // ------------------------------------------------------------------ entry points

        /// <summary>Campaign chest: shows exactly what ObjectiveRewardService.TryClaim granted.</summary>
        public void ShowObjectiveRewards(IReadOnlyList<GrantedObjectiveReward> granted, LevelObjectiveKind kind)
        {
            _entries.Clear();
            if (granted != null)
            {
                for (int i = 0; i < granted.Count; i++)
                {
                    if (granted[i].Amount > 0) _entries.Add(Resolve(granted[i]));
                }
            }

            ShowEntries(_entries, ThemeFor(kind));
        }

        /// <summary>Mission / milestone / season claims: shows exactly what was already granted, with a caller theme
        /// (subtitle "Mission Complete!" etc.). Grants nothing.</summary>
        public void ShowGrantedRewards(IReadOnlyList<GrantedObjectiveReward> granted, ChestRewardTheme theme)
        {
            _entries.Clear();
            if (granted != null)
            {
                for (int i = 0; i < granted.Count; i++)
                {
                    if (granted[i].Amount > 0) _entries.Add(Resolve(granted[i]));
                }
            }

            ShowEntries(_entries, theme ?? _clearTheme);
        }

        /// <summary>Generic entry point (future: daily, missions, events). Entries must be already-granted rewards.</summary>
        public void ShowEntries(IReadOnlyList<RewardRevealEntry> entries, ChestRewardTheme theme)
        {
            if (entries == null || entries.Count == 0)
            {
                return;
            }

            if (!ReferenceEquals(entries, _entries))
            {
                _entries.Clear();
                for (int i = 0; i < entries.Count; i++) _entries.Add(entries[i]);
            }

            _theme = theme ?? _clearTheme;
            gameObject.SetActive(true);
            Shown?.Invoke();
            transform.SetAsLastSibling();
            BuildCards();
            Layout();
            ApplyTheme();
            _t = 0f;
            _closeT = 0f;
            _cuesPlayed = 0;
            _cardCuesPlayed = 0;
            _burstDone = false;
            _spawnClock = 0f;
            for (int i = 0; i < _motes.Length; i++) _motes[i].Alive = false;
            if (_collectButton != null) _collectButton.interactable = true;
            _state = State.Revealing;
            ApplyTimeline();
            Cue(0, _openClip);
        }

        public ChestRewardTheme ThemeFor(LevelObjectiveKind kind)
        {
            switch (kind)
            {
                case LevelObjectiveKind.Hp50: return _hp50Theme;
                case LevelObjectiveKind.Perfect: return _perfectTheme;
                default: return _clearTheme;
            }
        }

        /// <summary>Android back: skip while revealing, collect when ready. True when it consumed the press.</summary>
        public bool TryHandleBack()
        {
            if (_state == State.Revealing) { SkipToEnd(); return true; }
            if (_state == State.Ready) { HandleCollect(); return true; }
            return _state == State.Closing;
        }

        // ------------------------------------------------------------------ build / layout

        private RewardRevealEntry Resolve(GrantedObjectiveReward reward)
        {
            switch (reward.Kind)
            {
                case ObjectiveRewardKind.Coins:
                    return new RewardRevealEntry(_coinsIcon, "Coins", reward.Amount, 0, true, new Color(1f, 0.82f, 0.25f));
                case ObjectiveRewardKind.Gems:
                    return new RewardRevealEntry(_gemsIcon, "Gems", reward.Amount, 0, true, new Color(0.85f, 0.45f, 1f));
                default:
                    if (_itemCatalog != null && _itemCatalog.TryGet(reward.ItemId, out MetaItemDefinition def) && def != null)
                    {
                        return new RewardRevealEntry(def.Icon, def.DisplayName, reward.Amount, (int)def.Rarity, false, Color.white);
                    }

                    return new RewardRevealEntry(null, reward.ItemId, reward.Amount, 0, false, Color.white);
            }
        }

        private void BuildCards()
        {
            _cardCount = _entries.Count;
            while (_cards.Count < _cardCount && _cardTemplate != null)
            {
                RewardCardView card = Instantiate(_cardTemplate, _cardsContent);
                card.name = "Card_" + _cards.Count;
                _cards.Add(card);
            }

            float stagger = _cardCount <= 6 ? 0.14f : Mathf.Max(0.05f, 0.9f / _cardCount);
            _cueRarity.Clear();
            for (int i = 0; i < _cards.Count; i++)
            {
                bool on = i < _cardCount;
                _cards[i].gameObject.SetActive(on);
                if (!on) continue;
                RewardRevealEntry e = _entries[i];
                int r = Mathf.Clamp(e.RarityIndex, 0, 4);
                Sprite frame = e.IsCurrency && _currencyFrame != null ? _currencyFrame : _rarityFrames.Length > r ? _rarityFrames[r] : null;
                Color glow = e.IsCurrency ? e.CurrencyGlow : RarityGlow[r];
                _cards[i].Bind(e.Icon, frame, glow, e.Name, e.Amount, !e.IsCurrency && r >= 3);
                _cards[i].Arm(TCards + i * stagger);
                _cueRarity.Add(e.IsCurrency ? 0 : r);
            }

            _cardsEnd = TCards + Mathf.Max(0, _cardCount - 1) * stagger + CardTime;
        }

        /// <summary>Columns by count (1-3 one row, 4 = 2x2, 5-6 = 3 per row, 7+ = 4 per row, scroll after 2 rows);
        /// every row centred; panel height follows the rows; chest sits above the panel; the whole group is centred.</summary>
        private void Layout()
        {
            int n = Mathf.Max(1, _cardCount);
            int cols = n <= 3 ? n : n == 4 ? 2 : n <= 6 ? 3 : 4;
            int rows = (n + cols - 1) / cols;
            int visibleRows = Mathf.Min(rows, cols == 4 ? 2 : 2);
            Vector2 cell = cols == 4 ? new Vector2(196f, 252f) : new Vector2(236f, 290f);

            float contentH = rows * cell.y + (rows - 1) * CardSpacing + 24f;
            float viewH = visibleRows * cell.y + (visibleRows - 1) * CardSpacing + 24f;
            for (int i = 0; i < _cardCount; i++)
            {
                int row = i / cols;
                int inRow = Mathf.Min(cols, n - row * cols);
                int col = i % cols;
                float rowW = inRow * cell.x + (inRow - 1) * CardSpacing;
                var rt = (RectTransform)_cards[i].transform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = cell;
                rt.anchoredPosition = new Vector2(-rowW * 0.5f + cell.x * 0.5f + col * (cell.x + CardSpacing), -12f - cell.y * 0.5f - row * (cell.y + CardSpacing));
            }

            if (_cardsContent != null) _cardsContent.sizeDelta = new Vector2(_cardsContent.sizeDelta.x, contentH);
            if (_viewport != null) _viewport.sizeDelta = new Vector2(_viewport.sizeDelta.x, viewH);
            if (_scroll != null)
            {
                _scroll.vertical = rows > visibleRows;
                _scroll.verticalNormalizedPosition = 1f;
            }

            // header 150 + subtitle 70 + grid + button area 200
            float panelH = 150f + 70f + viewH + 210f;
            if (_panel != null) _panel.sizeDelta = new Vector2(_panel.sizeDelta.x, panelH);
            if (_viewport != null) _viewport.anchoredPosition = new Vector2(0f, -220f);

            // chest block sits fully above the header (header pokes ~65 px above the panel top)
            const float chestBlock = 360f;
            float total = chestBlock + panelH;
            float top = total * 0.5f + 30f;
            _chestFinalPos = new Vector2(0f, top - 150f);
            _panelTopY = top - chestBlock;
            _chestIntroPos = new Vector2(0f, 120f);
            if (_panel != null) _panel.anchoredPosition = new Vector2(0f, _panelTopY);
        }

        private void ApplyTheme()
        {
            ChestRewardTheme th = _theme;
            if (_header != null && th.Header != null) _header.sprite = th.Header;
            if (_title != null) _title.text = string.IsNullOrEmpty(th.Title) ? "YOUR REWARDS" : th.Title;
            if (_subtitle != null) _subtitle.text = th.Subtitle;
            if (_chest != null) _chest.sprite = ClosedSprite;
        }

        // ------------------------------------------------------------------ update

        private void Update()
        {
            if (_state == State.Hidden)
            {
                return;
            }

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (_state == State.Revealing)
            {
                _t += dt;
                for (int i = 0; i < _cardCount; i++) _cards[i].Tick(dt);
                PlayCardCues();
                if (_t >= _cardsEnd + ShineTime + ButtonTime)
                {
                    _state = State.Ready;
                }
            }
            else if (_state == State.Closing)
            {
                _closeT += dt;
                if (_closeT >= CloseTime)
                {
                    FinishClose();
                    return;
                }
            }

            ApplyTimeline();
            if (_state == State.Closing) ApplyClose(); // after the timeline so the close wins
            UpdateMotes(dt);
            Idle(dt);
        }

        private void ApplyTimeline()
        {
            ChestRewardTheme th = _theme ?? _clearTheme;
            float t = _t;

            // dim
            if (_dimGroup != null && _state != State.Closing) _dimGroup.alpha = Mathf.Clamp01(t / TDim);

            // chest entrance (rise + overshoot), charge shake, then move above the panel
            float e = Mathf.Clamp01((t - TEnter0) / (TEnter1 - TEnter0));
            float back = 1f + 2.6f * Mathf.Pow(e - 1f, 3f) + 1.6f * Mathf.Pow(e - 1f, 2f);
            float charge = Mathf.Clamp01((t - TEnter1) / (TOpen - TEnter1));
            float move = Smooth(Mathf.Clamp01((t - TMove0) / (TMove1 - TMove0)));
            if (_stage != null)
            {
                Vector2 intro = _chestIntroPos + new Vector2(0f, (1f - e) * -260f);
                _stage.anchoredPosition = Vector2.Lerp(intro, _chestFinalPos, move);
                float introScale = Mathf.LerpUnclamped(0.65f, 1f, back) * 1.25f;
                _stage.localScale = Vector3.one * Mathf.Lerp(introScale, 0.82f, move);
                if (_stageBack != null)
                {
                    _stageBack.anchoredPosition = _stage.anchoredPosition;
                    _stageBack.localScale = _stage.localScale;
                }
            }

            if (_chestBody != null)
            {
                float shake = t < TOpen ? charge * charge * 14f : 0f;
                float wobble = t < TOpen ? Mathf.Sin(t * 70f) * shake : 0f;
                _chestBody.anchoredPosition = new Vector2(wobble, Mathf.Abs(Mathf.Sin(t * 47f)) * shake * 0.4f);
                _chestBody.localEulerAngles = new Vector3(0f, 0f, t < TOpen ? Mathf.Sin(t * 55f) * shake * 0.25f : 0f);
                float pop = t >= TOpen ? Mathf.Exp(-(t - TOpen) * 9f) * 0.18f : 0f;
                _chestBody.localScale = Vector3.one * (1f + pop);
            }

            if (_chest != null) _chest.sprite = t >= TOpen ? OpenSprite : ClosedSprite;

            float opened = Mathf.Clamp01((t - TOpen) / 0.25f);
            SetColor(_chestGlow, th.Glow, Mathf.Clamp01(e * 0.35f + charge * 0.5f + opened * 0.25f) * 0.9f);
            SetColor(_ring, th.Ring, Mathf.Clamp01(charge * 1.4f) * (1f - opened * 0.45f));
            if (_ring != null) _ring.rectTransform.localScale = Vector3.one * (0.75f + charge * 0.3f + opened * 0.35f);
            SetColor(_rays, th.Rays, opened * 0.75f);
            SetColor(_rays2, th.StarBurst ? th.Ring : th.Rays, opened * (th.StarBurst ? 0.55f : 0.3f));
            if (_rays != null) _rays.rectTransform.localScale = Vector3.one * (0.6f + opened * 0.55f);

            // flash
            if (_flash != null)
            {
                float f = t >= TOpen ? Mathf.Exp(-(t - TOpen) * 7f) * th.Flash : 0f;
                _flash.color = new Color(1f, 1f, 1f, f);
            }

            if (t >= TOpen && !_burstDone)
            {
                _burstDone = true;
                Burst(th);
                Cue(2, _burstClip);
            }
            else if (t >= TEnter1) Cue(1, _chargeClip);

            // panel
            float p = Mathf.Clamp01((t - TPanel0) / (TPanel1 - TPanel0));
            float pb = 1f + 2.2f * Mathf.Pow(p - 1f, 3f) + 1.2f * Mathf.Pow(p - 1f, 2f);
            if (_panelGroup != null && _state != State.Closing)
            {
                _panelGroup.alpha = Mathf.Clamp01(p * 2f);
                _panelGroup.blocksRaycasts = p > 0.5f;
            }

            if (_panel != null && _state != State.Closing) _panel.localScale = Vector3.one * Mathf.LerpUnclamped(0.8f, 1f, pb);

            // light sweep after the last card, then the COLLECT button
            if (_shine != null)
            {
                float s = Mathf.Clamp01((t - _cardsEnd) / ShineTime);
                float w = _panel != null ? _panel.rect.width : 900f;
                _shine.anchoredPosition = new Vector2(Mathf.Lerp(-w, w, s), 0f);
                _shine.gameObject.SetActive(s > 0f && s < 1f);
            }

            if (_collectGroup != null && _state != State.Closing)
            {
                float b = Mathf.Clamp01((t - _cardsEnd - ShineTime * 0.5f) / ButtonTime);
                float bb = 1f + 2.6f * Mathf.Pow(b - 1f, 3f) + 1.6f * Mathf.Pow(b - 1f, 2f);
                _collectGroup.alpha = b;
                _collectGroup.interactable = b >= 1f;
                _collectGroup.blocksRaycasts = b >= 1f;
                _collectGroup.transform.localScale = Vector3.one * Mathf.LerpUnclamped(0.6f, 1f, bb);
            }
        }

        private void Idle(float dt)
        {
            ChestRewardTheme th = _theme ?? _clearTheme;
            _raysAngle += dt * th.RaySpin;
            if (_rays != null) _rays.rectTransform.localEulerAngles = new Vector3(0f, 0f, _raysAngle);
            if (_rays2 != null) _rays2.rectTransform.localEulerAngles = new Vector3(0f, 0f, -_raysAngle * 0.6f + 13f);
            if (_ring != null) _ring.rectTransform.localEulerAngles = new Vector3(0f, 0f, -_raysAngle * 2.2f);
            for (int i = 0; i < _hexes.Length; i++)
            {
                Image h = _hexes[i];
                if (h == null) continue;
                float a = (0.035f + 0.03f * Mathf.Sin(_t * 0.9f + i * 1.7f)) * (_dimGroup != null ? _dimGroup.alpha : 1f);
                h.color = new Color(th.Glow.r, th.Glow.g, th.Glow.b, a);
                h.rectTransform.localEulerAngles = new Vector3(0f, 0f, _raysAngle * (i % 2 == 0 ? 0.3f : -0.25f));
            }
        }

        // ------------------------------------------------------------------ sparkles (pooled images)

        private void Burst(ChestRewardTheme th)
        {
            int count = Mathf.Min(th.Sparkles, _motes.Length);
            for (int i = 0; i < count; i++)
            {
                float ang = (i / (float)count) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.2f, 0.2f);
                float speed = UnityEngine.Random.Range(380f, th.StarBurst ? 820f : 620f);
                Spawn(i, Vector2.zero, new Vector2(Mathf.Cos(ang), Mathf.Sin(ang) * 0.8f + 0.25f) * speed, UnityEngine.Random.Range(0.6f, 1.0f), UnityEngine.Random.Range(26f, th.StarBurst ? 58f : 44f));
            }
        }

        private void Spawn(int i, Vector2 pos, Vector2 vel, float life, float size)
        {
            _motes[i].Pos = pos;
            _motes[i].Vel = vel;
            _motes[i].Age = 0f;
            _motes[i].Life = life;
            _motes[i].Size = size;
            _motes[i].Spin = UnityEngine.Random.Range(-180f, 180f);
            _motes[i].Alive = true;
        }

        private void UpdateMotes(float dt)
        {
            ChestRewardTheme th = _theme ?? _clearTheme;
            // charge: motes rise from below the chest; after opening, a few calm motes keep floating
            bool charging = _t >= TEnter1 && _t < TOpen;
            bool idle = _t >= TOpen + 0.9f && _state != State.Closing;
            if (charging || idle)
            {
                _spawnClock -= dt;
                if (_spawnClock <= 0f)
                {
                    _spawnClock = charging ? 0.05f : 0.35f;
                    for (int i = 0; i < _motes.Length; i++)
                    {
                        if (_motes[i].Alive) continue;
                        Vector2 p = charging ? new Vector2(UnityEngine.Random.Range(-120f, 120f), -90f) : new Vector2(UnityEngine.Random.Range(-170f, 170f), UnityEngine.Random.Range(-60f, 60f));
                        Vector2 v = charging ? new Vector2(UnityEngine.Random.Range(-20f, 20f), UnityEngine.Random.Range(160f, 260f)) : new Vector2(UnityEngine.Random.Range(-10f, 10f), UnityEngine.Random.Range(30f, 70f));
                        Spawn(i, p, v, charging ? 0.6f : 1.6f, UnityEngine.Random.Range(14f, 28f));
                        break;
                    }
                }
            }

            for (int i = 0; i < _motes.Length; i++)
            {
                Image img = _sparkles[i];
                if (img == null) continue;
                if (!_motes[i].Alive)
                {
                    if (img.enabled) img.enabled = false;
                    continue;
                }

                _motes[i].Age += dt;
                float k = _motes[i].Age / _motes[i].Life;
                if (k >= 1f)
                {
                    _motes[i].Alive = false;
                    img.enabled = false;
                    continue;
                }

                _motes[i].Vel *= 1f - Mathf.Min(1f, dt * 2.6f);
                _motes[i].Pos += _motes[i].Vel * dt;
                if (!img.enabled) img.enabled = true;
                RectTransform rt = img.rectTransform;
                rt.anchoredPosition = _motes[i].Pos;
                float s = _motes[i].Size * (1f - k * 0.5f) * (0.75f + 0.25f * Mathf.Sin(_motes[i].Age * 18f + i));
                rt.sizeDelta = new Vector2(s, s);
                rt.localEulerAngles = new Vector3(0f, 0f, _motes[i].Spin * _motes[i].Age);
                img.color = new Color(th.Sparkle.r, th.Sparkle.g, th.Sparkle.b, Mathf.Sin(k * Mathf.PI));
            }
        }

        // ------------------------------------------------------------------ input

        private void HandleBackdropTap()
        {
            if (_state == State.Revealing)
            {
                SkipToEnd();
            }
            else if (_state == State.Ready && _tapOutsideToCollect)
            {
                HandleCollect();
            }
        }

        private void HandlePanelTap()
        {
            if (_state == State.Revealing) SkipToEnd();
        }

        /// <summary>Shows everything at once. Visual only: no reward is granted again.</summary>
        public void SkipToEnd()
        {
            if (_state != State.Revealing)
            {
                return;
            }

            float end = _cardsEnd + ShineTime + ButtonTime;
            if (_t < TOpen)
            {
                _t = TOpen;
                ApplyTimeline(); // plays the burst once
            }

            _t = end;
            for (int i = 0; i < _cardCount; i++) _cards[i].Finish();
            _cardCuesPlayed = _cardCount;
            _state = State.Ready;
            ApplyTimeline();
        }

        private void HandleCollect()
        {
            if (_state == State.Revealing)
            {
                SkipToEnd();
                return;
            }

            if (_state != State.Ready)
            {
                return; // already closing: ignore double taps
            }

            _state = State.Closing;
            _closeT = 0f;
            if (_collectButton != null) _collectButton.interactable = false;
            Play(_collectClip);
        }

        private void ApplyClose()
        {
            float k = Mathf.Clamp01(_closeT / CloseTime);
            float glow = Mathf.Sin(Mathf.Clamp01(k * 2f) * Mathf.PI);
            for (int i = 0; i < _cardCount; i++) _cards[i].SetCollectGlow(glow);
            float fade = Mathf.Clamp01((k - 0.3f) / 0.7f);
            if (_panel != null) _panel.localScale = Vector3.one * Mathf.Lerp(1f, 0.9f, fade);
            if (_panelGroup != null) _panelGroup.alpha = 1f - fade;
            if (_collectGroup != null) _collectGroup.transform.localScale = Vector3.one * (1f - 0.08f * Mathf.Sin(Mathf.Clamp01(k * 3f) * Mathf.PI));
            if (_stage != null) _stage.localScale = Vector3.one * Mathf.Lerp(0.82f, 0.6f, fade);
            if (_stageBack != null) _stageBack.localScale = Vector3.one * Mathf.Lerp(0.82f, 0.6f, fade);
            if (_dimGroup != null) _dimGroup.alpha = 1f - fade;
        }

        private void FinishClose()
        {
            _state = State.Hidden;
            for (int i = 0; i < _motes.Length; i++)
            {
                _motes[i].Alive = false;
                if (_sparkles[i] != null) _sparkles[i].enabled = false;
            }

            Play(_closeClip);
            gameObject.SetActive(false);
            Closed?.Invoke();
        }

        private void OnDisable()
        {
            // closed by something else (scene change, tab switch): never leave a dim behind
            if (_state != State.Hidden)
            {
                _state = State.Hidden;
            }
        }

        // ------------------------------------------------------------------ audio

        private void PlayCardCues()
        {
            while (_cardCuesPlayed < _cardCount && _cardCuesPlayed < _cueRarity.Count)
            {
                float stagger = _cardCount <= 6 ? 0.14f : Mathf.Max(0.05f, 0.9f / _cardCount);
                if (_t < TCards + _cardCuesPlayed * stagger + 0.25f) break;
                Play(_cueRarity[_cardCuesPlayed] >= 3 && _rareCardClip != null ? _rareCardClip : _cardClip);
                _cardCuesPlayed++;
            }
        }

        private void Cue(int bit, AudioClip clip)
        {
            int mask = 1 << bit;
            if ((_cuesPlayed & mask) != 0) return;
            _cuesPlayed |= mask;
            Play(clip);
        }

        private void Play(AudioClip clip)
        {
            if (clip == null || _audio == null) return;
            float volume = 1f;
            if (_settings != null) volume = _settings.Current.MasterVolume * _settings.Current.SfxVolume;
            if (volume > 0.001f) _audio.PlayOneShot(clip, volume);
        }

        // ------------------------------------------------------------------ helpers

        private static float Smooth(float x) => x * x * (3f - 2f * x);

        private static void SetColor(Image img, Color c, float a)
        {
            if (img != null) img.color = new Color(c.r, c.g, c.b, Mathf.Clamp01(a));
        }
    }
}
