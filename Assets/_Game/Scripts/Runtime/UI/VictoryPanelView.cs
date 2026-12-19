using System;
using System.Collections.Generic;
using System.Text;
using AlienDefense.Progression;
using AlienDefense.UI.MainMenu;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI
{
    /// <summary>The victory screen: the level result, this match's top damage sources, the rewards that were granted,
    /// and Next. Two panels hang off it - a reward detail popup and the full damage statistics - both pre-built and
    /// reused rather than instantiated per click.
    ///
    /// Strictly a presenter of <see cref="LevelVictoryResult"/>: rewards are already granted and saved by the time
    /// Show is called, so nothing here can hand them out twice (tapping a reward only opens its detail popup), and
    /// Next only raises an event for GameStateUIController to navigate with.</summary>
    public sealed class VictoryPanelView : MonoBehaviour
    {
        /// <summary>One reward tile in the grid.</summary>
        [Serializable]
        public struct RewardItem
        {
            public GameObject Root;
            public Button Button;
            public Image Frame;
            public Image Icon;
            public TMP_Text AmountText;
        }

        private const float CountUpDuration = 0.7f;

        [Header("Root")]
        [SerializeField]
        private CanvasGroup _overlayGroup;

        [SerializeField]
        private RectTransform _mainPanel;

        [SerializeField]
        [Tooltip("Optional. Golden glow / sparkles behind the panel (a green toxic glow on the defeat panel).")]
        private CanvasGroup _victoryVfx;

        [SerializeField]
        [Tooltip("Optional (victory only). Animated rays, sparkles, fireworks and the Next glow - started with the " +
                 "reveal, cleared on Next.")]
        private VictoryCelebrationView _celebration;

        [SerializeField]
        [Tooltip("Optional (victory only). The rigged alien cheering behind the header.")]
        private VictoryAlienDisplay _alien;

        [Header("Header")]
        [SerializeField]
        private TMP_Text _levelText;

        [SerializeField]
        private TMP_Text _resultText;

        [Header("Damage leaders")]
        [SerializeField]
        [Tooltip("The gold / silver / bronze podium (it also owns the \"no damage\" label).")]
        private DamageLeadersView _leaders;

        [SerializeField]
        private Button _statisticsButton;

        [Header("Rewards")]
        [SerializeField]
        [Tooltip("Pre-built reward tiles. When a level grants more rewards than there are tiles, the first one is " +
            "cloned (once - the clones are kept and reused).")]
        private RewardItem[] _rewardItems = new RewardItem[0];

        [SerializeField]
        [Tooltip("Optional. The area the tiles are laid out in; defaults to the first tile's parent.")]
        private RectTransform _rewardGrid;

        [SerializeField]
        [Tooltip("Gap between reward tiles (x, y) in canvas units.")]
        private Vector2 _rewardSpacing = new Vector2(26f, 24f);

        [SerializeField, Min(1)]
        private int _maxRewardColumns = 5;

        [SerializeField, Min(0f)]
        [Tooltip("Inner margin kept free around the grid.")]
        private float _rewardGridPadding = 12f;

        [SerializeField]
        [Tooltip("Optional. Shown when the level granted nothing.")]
        private GameObject _noRewardLabel;

        [SerializeField]
        private Button _nextButton;

        [Header("Reward detail popup")]
        [SerializeField]
        private CanvasGroup _rewardPopup;

        [SerializeField]
        private RectTransform _rewardPopupPanel;

        [SerializeField]
        private Image _rewardPopupHeader;

        [SerializeField]
        private TMP_Text _rewardPopupTitle;

        [SerializeField]
        private Image _rewardPopupIcon;

        [SerializeField]
        private TMP_Text _rewardPopupAmount;

        [SerializeField]
        private TMP_Text _rewardPopupDescription;

        [SerializeField]
        private Button _rewardPopupClose;

        [Header("Damage statistics popup")]
        [SerializeField]
        [Tooltip("The level's shared statistics popup (also used by the pause and the other result panel).")]
        private DamageStatisticsPopupView _statisticsPopup;

        [Header("Galactic Missions strip (optional)")]
        [SerializeField]
        [Tooltip("Compact line listing the missions this win completed; rewards are claimed in the Missions screen.")]
        private GameObject _missionStrip;

        [SerializeField]
        private TMP_Text _missionStripText;

        [SerializeField]
        [Tooltip("V2 strip (animated, MISSIONS button). When set it replaces the plain text strip.")]
        private VictoryMissionStripView _missionStripView;

        /// <summary>The strip's MISSIONS button: leave to MainMenu and open the Missions screen.</summary>
        public event Action MissionsClicked;

        [Header("Data")]
        [SerializeField]
        private VictoryRewardCatalog _rewardCatalog;

        [SerializeField]
        [Tooltip("Shown while the base finished untouched.")]
        private string _perfectClearText = "Perfect Clear";

        [SerializeField]
        [Tooltip("Shown when the base finished below 50% HP.")]
        private string _clearText = "Clear";

        [SerializeField]
        private string _completedText = "Level Complete";

        /// <summary>Raised when Next is tapped (once - the button disables itself).</summary>
        public event Action NextClicked;

        private readonly List<RewardItem> _rewardPool = new List<RewardItem>();
        private LevelVictoryResult _result;
        private Sequence _introSequence;
        private Tween _popupTween;
        private bool _listenersWired;
        private bool _resultShown;
        private bool _nextRaised;
        private float _rewardItemScale = 1f;
        private Vector2 _iconInsetSize;
        private bool _hasIconInsetSize;

        private void Awake()
        {
            WireListeners();
        }

        private void WireListeners()
        {
            if (_listenersWired)
            {
                return;
            }

            _listenersWired = true;
            if (_nextButton != null)
            {
                _nextButton.onClick.AddListener(HandleNextClicked);
            }

            if (_missionStripView != null)
            {
                _missionStripView.MissionsClicked += HandleMissionsClicked;
            }

            if (_statisticsButton != null)
            {
                _statisticsButton.onClick.AddListener(OpenStatistics);
            }

            if (_rewardPopupClose != null)
            {
                _rewardPopupClose.onClick.AddListener(CloseRewardDetail);
            }

            _rewardPool.Clear();
            for (int i = 0; i < _rewardItems.Length; i++)
            {
                AddToPool(_rewardItems[i]);
            }
        }

        /// <summary>Fills the panel from the finished level and plays the reveal. Safe to call again (a re-show
        /// restarts the animation rather than stacking tweens).</summary>
        public void Show(LevelVictoryResult result)
        {
            WireListeners();
            _result = result;
            _resultShown = false;
            _introSequence?.Kill(); // before anything else, so the old reveal cannot re-enable Next
            _introSequence = null;

            HidePopupImmediate(_rewardPopup);
            if (_statisticsPopup != null)
            {
                _statisticsPopup.HideImmediate();
            }

            _nextRaised = false;
            if (_nextButton != null)
            {
                _nextButton.interactable = false; // enabled once the reveal has put everything on screen
            }

            PopulateHeader();
            PopulateLeaders();
            PopulateRewards();
            PopulateMissionStrip();

            // The result is on the panel from here on; Next may leave (the reveal only animates it in).
            _resultShown = result != null;
            PlayIntro();
        }

        /// <summary>"2 missions completed: Zombie Hunter, Alien Defender - claim in Missions". Hidden when none (and on
        /// a defeat, which never completes missions).</summary>
        private void PopulateMissionStrip()
        {
            if (_missionStripView != null)
            {
                PopulateMissionStripV2();
                return;
            }

            if (_missionStrip == null)
            {
                return;
            }

            IReadOnlyList<string> titles = _result != null && !_result.IsDefeat ? _result.CompletedMissionTitles : null;
            int count = titles != null ? titles.Count : 0;
            _missionStrip.SetActive(count > 0);
            if (count == 0 || _missionStripText == null)
            {
                return;
            }

            var sb = new System.Text.StringBuilder(96);
            sb.Append(count == 1 ? "Mission complete: " : count + " missions complete: ");
            int shown = Mathf.Min(count, 2);
            for (int i = 0; i < shown; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(titles[i]);
            }

            if (count > shown) sb.Append(" +").Append(count - shown);
            sb.Append("  <color=#FFD54A>Claim in Missions!</color>");
            _missionStripText.text = sb.ToString();
        }

        /// <summary>"3 GALACTIC OBJECTIVES COMPLETED!" + honors / personal best line + MISSIONS button (V2 strip). Only
        /// what this win really completed; hidden on a defeat or when nothing qualified.</summary>
        private void PopulateMissionStripV2()
        {
            if (_missionStrip != null && _missionStrip != _missionStripView.gameObject) _missionStrip.SetActive(false);
            bool win = _result != null && !_result.IsDefeat;
            int missions = win ? _result.CompletedMissionTitles.Count : 0;
            int honors = win ? _result.UnlockedHonorTitles.Count : 0;
            bool best = win && _result.IsNewPersonalBest;
            if (missions == 0 && !best)
            {
                _missionStripView.Hide();
                return;
            }

            string headline = missions > 0
                ? (missions == 1 ? "1 GALACTIC OBJECTIVE COMPLETED!" : missions + " GALACTIC OBJECTIVES COMPLETED!")
                : "NEW PERSONAL BEST!";
            var sb = new StringBuilder(96);
            if (honors > 0) sb.Append("<color=#FFD45B>Honor unlocked: ").Append(_result.UnlockedHonorTitles[0]).Append(honors > 1 ? " +" + (honors - 1) : string.Empty).Append("</color>");
            if (best && missions > 0)
            {
                if (sb.Length > 0) sb.Append("   ");
                sb.Append("<color=#AB65FF>New personal best +").Append(_result.PersonalBestImprovement.ToString("N0")).Append("</color>");
            }
            else if (best)
            {
                sb.Append("Level score +").Append(_result.PersonalBestImprovement.ToString("N0"));
            }

            if (sb.Length == 0 && missions > 0)
            {
                sb.Append(_result.CompletedMissionTitles[0]);
                if (missions > 1) sb.Append(", ").Append(_result.CompletedMissionTitles[1]);
                if (missions > 2) sb.Append(" +").Append(missions - 2);
            }

            _missionStripView.Show(headline, sb.ToString(), "MISSIONS");
        }

        private void PopulateHeader()
        {
            if (_levelText != null)
            {
                _levelText.text = _result != null ? _result.LevelDisplayName : string.Empty;
            }

            if (_resultText != null)
            {
                _resultText.text = BuildResultLine();
            }
        }

        /// <summary>Win: 100% base HP -> "Perfect Clear"; 50-99% -> "Remaining HP: 62%" (same wording and colour
        /// thresholds MainMenu prints under the level title); below 50% -> "Clear". Loss: always "Remaining HP: N%".</summary>
        private string BuildResultLine()
        {
            if (_result == null)
            {
                return string.Empty;
            }

            if (_result.IsDefeat)
            {
                int left = _result.MaxBaseHealth > 0 ? _result.RemainingHpPercent : 0;
                return $"Remaining HP: <color={LevelStatusFormatter.PercentColorHex(left)}>{left}%</color>";
            }

            if (_result.IsPerfectClear)
            {
                return _perfectClearText;
            }

            if (_result.MaxBaseHealth <= 0)
            {
                return _completedText;
            }

            int percent = _result.RemainingHpPercent;
            if (percent < 50)
            {
                return _clearText;
            }

            return $"Remaining HP: <color={LevelStatusFormatter.PercentColorHex(percent)}>{percent}%</color>";
        }

        private IReadOnlyList<DamageResultEntry> Sources =>
            _result != null ? _result.DamageSources : Array.Empty<DamageResultEntry>();

        private IReadOnlyList<VictoryReward> Rewards =>
            _result != null ? _result.Rewards : Array.Empty<VictoryReward>();

        private void PopulateLeaders()
        {
            IReadOnlyList<DamageResultEntry> sources = Sources;
            if (_leaders != null)
            {
                _leaders.Show(sources);
            }

            if (_statisticsButton != null)
            {
                _statisticsButton.gameObject.SetActive(sources.Count > 0);
            }
        }

        private void PopulateRewards()
        {
            IReadOnlyList<VictoryReward> rewards = Rewards;
            EnsureRewardSlots(rewards.Count);

            for (int i = 0; i < _rewardPool.Count; i++)
            {
                RewardItem item = _rewardPool[i];
                bool used = i < rewards.Count;
                if (item.Root != null)
                {
                    item.Root.SetActive(used);
                }

                if (!used)
                {
                    continue;
                }

                VictoryReward reward = rewards[i];
                VictoryRewardCatalog.Entry entry = GetEntry(reward.Type);

                SetIcon(item.Icon, entry.Icon);
                FitIcon(item, entry.IconHasOwnFrame);

                if (item.Frame != null)
                {
                    item.Frame.color = entry.IconHasOwnFrame ? Color.clear : entry.HeaderColor; // clear still takes taps
                }

                if (item.AmountText != null)
                {
                    item.AmountText.text = CurrencyFormatter.Format(reward.Amount);
                }
            }

            LayoutRewards(rewards.Count);

            if (_noRewardLabel != null)
            {
                _noRewardLabel.SetActive(rewards.Count == 0);
            }
        }

        /// <summary>Card art brings its own frame, so it fills the whole tile; plain icons (coins, XP) keep the inset
        /// they were built with inside the coloured frame.</summary>
        private void FitIcon(RewardItem item, bool fillTile)
        {
            var icon = item.Icon != null ? item.Icon.rectTransform : null;
            var frame = item.Frame != null ? item.Frame.rectTransform : null;
            if (icon == null || frame == null)
            {
                return;
            }

            if (!_hasIconInsetSize)
            {
                _iconInsetSize = icon.sizeDelta;
                _hasIconInsetSize = true;
            }

            icon.sizeDelta = fillTile ? frame.sizeDelta : _iconInsetSize;
        }

        /// <summary>More rewards than pre-built tiles: clone the first tile until there are enough. Clones are kept,
        /// so re-opening the panel never instantiates again.</summary>
        private void EnsureRewardSlots(int count)
        {
            if (_rewardPool.Count >= count || _rewardPool.Count == 0 || _rewardPool[0].Root == null)
            {
                return;
            }

            RewardItem template = _rewardPool[0];
            Transform parent = template.Root.transform.parent;
            while (_rewardPool.Count < count)
            {
                GameObject clone = Instantiate(template.Root, parent, false);
                clone.name = template.Root.name + "_" + (_rewardPool.Count + 1);
                Transform templateRoot = template.Root.transform;
                AddToPool(new RewardItem
                {
                    Root = clone,
                    Button = Counterpart(template.Button, templateRoot, clone.transform),
                    Frame = Counterpart(template.Frame, templateRoot, clone.transform),
                    Icon = Counterpart(template.Icon, templateRoot, clone.transform),
                    AmountText = Counterpart(template.AmountText, templateRoot, clone.transform),
                });
            }
        }

        private void AddToPool(RewardItem item)
        {
            int index = _rewardPool.Count;
            _rewardPool.Add(item);
            if (item.Button != null)
            {
                item.Button.onClick.AddListener(() => OpenRewardDetail(index));
            }
        }

        /// <summary>The component in <paramref name="cloneRoot"/> sitting where <paramref name="original"/> sits
        /// under <paramref name="templateRoot"/>.</summary>
        private static T Counterpart<T>(T original, Transform templateRoot, Transform cloneRoot) where T : Component
        {
            if (original == null)
            {
                return null;
            }

            var path = new StringBuilder();
            for (Transform cursor = original.transform; cursor != null && cursor != templateRoot; cursor = cursor.parent)
            {
                path.Insert(0, path.Length > 0 ? cursor.name + "/" : cursor.name);
            }

            Transform match = path.Length == 0 ? cloneRoot : cloneRoot.Find(path.ToString());
            return match != null ? match.GetComponent<T>() : null;
        }

        /// <summary>Centres the used tiles in the reward area: one row up to 4, two balanced rows up to 8 (4+4,
        /// 3+3, ...), then rows of <see cref="_maxRewardColumns"/>. The whole block is scaled down when it would
        /// not fit, so tiles never overlap or leave the panel on any aspect ratio.</summary>
        private void LayoutRewards(int count)
        {
            _rewardItemScale = 1f;
            if (count <= 0 || _rewardPool.Count == 0 || _rewardPool[0].Root == null)
            {
                return;
            }

            RectTransform area = _rewardGrid != null ? _rewardGrid : _rewardPool[0].Root.transform.parent as RectTransform;
            var templateRect = _rewardPool[0].Root.transform as RectTransform;
            if (area == null || templateRect == null)
            {
                return;
            }

            Vector2 tile = templateRect.sizeDelta;
            int maxColumns = Mathf.Max(1, _maxRewardColumns);
            int columns = count <= 4 ? count : count <= 8 ? Mathf.CeilToInt(count * 0.5f) : maxColumns;
            columns = Mathf.Clamp(columns, 1, maxColumns);
            int rows = Mathf.CeilToInt(count / (float)columns);

            float gridWidth = columns * tile.x + (columns - 1) * _rewardSpacing.x;
            float gridHeight = rows * tile.y + (rows - 1) * _rewardSpacing.y;
            Rect bounds = area.rect;
            float availableWidth = Mathf.Max(1f, bounds.width - 2f * _rewardGridPadding);
            float availableHeight = Mathf.Max(1f, bounds.height - 2f * _rewardGridPadding);
            float scale = Mathf.Min(1f, availableWidth / Mathf.Max(1f, gridWidth), availableHeight / Mathf.Max(1f, gridHeight));
            _rewardItemScale = scale;

            // Positions are relative to the area's centre, whatever its pivot is.
            Vector2 centre = new Vector2((0.5f - area.pivot.x) * bounds.width, (0.5f - area.pivot.y) * bounds.height);
            for (int i = 0; i < count; i++)
            {
                int row = i / columns;
                int column = i % columns;
                int inRow = Mathf.Min(columns, count - row * columns);
                float rowWidth = inRow * tile.x + (inRow - 1) * _rewardSpacing.x;
                float x = -rowWidth * 0.5f + tile.x * 0.5f + column * (tile.x + _rewardSpacing.x);
                float y = gridHeight * 0.5f - tile.y * 0.5f - row * (tile.y + _rewardSpacing.y);

                var rect = _rewardPool[i].Root.transform as RectTransform;
                if (rect == null)
                {
                    continue;
                }

                rect.anchorMin = new Vector2(area.pivot.x, area.pivot.y);
                rect.anchorMax = rect.anchorMin;
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = centre + new Vector2(x, y) * scale;
                rect.localScale = Vector3.one * scale;
            }
        }

        private static string FormatDamage(float damage)
        {
            return CurrencyFormatter.Format((long)Math.Round(Math.Max(0f, damage)));
        }

        private static void SetIcon(Image image, Sprite sprite)
        {
            if (image == null)
            {
                return;
            }

            image.sprite = sprite;
            image.enabled = sprite != null;
        }

        // ------------------------------------------------------------------------------------------------------------
        // Reveal
        // ------------------------------------------------------------------------------------------------------------

        /// <summary>Overlay, panel, header, leaders, then the rewards popping in one after another, then Next.
        /// Unscaled so the reveal still plays if something froze the game clock.</summary>
        private void PlayIntro()
        {
            _introSequence?.Kill();

            if (_overlayGroup != null)
            {
                _overlayGroup.alpha = 0f;
            }

            if (_mainPanel != null)
            {
                _mainPanel.localScale = Vector3.one * (_celebration != null ? 0.92f : 0.85f);
            }

            if (_victoryVfx != null)
            {
                _victoryVfx.alpha = 0f;
            }

            SetAlpha(_levelText, 0f);
            SetAlpha(_resultText, 0f);
            int podiumSlots = _leaders != null ? _leaders.SlotCount : 0;
            for (int i = 0; i < podiumSlots; i++)
            {
                RectTransform slot = _leaders.GetSlotRoot(i);
                SetScale(slot != null ? slot.gameObject : null, Vector3.one * 0.6f);
                SetGroupAlpha(slot != null ? slot.gameObject : null, 0f);
            }

            foreach (RewardItem item in _rewardPool)
            {
                SetScale(item.Root, Vector3.zero);
            }

            if (_nextButton != null)
            {
                _nextButton.transform.localScale = Vector3.zero;
            }

            _introSequence = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);

            if (_overlayGroup != null)
            {
                _introSequence.Insert(0f, Fade(_overlayGroup, 1f, 0.18f));
            }

            if (_mainPanel != null)
            {
                _introSequence.Insert(0.10f, _mainPanel.DOScale(1.03f, 0.18f).SetEase(Ease.OutQuad));
                _introSequence.Insert(0.28f, _mainPanel.DOScale(1f, 0.12f).SetEase(Ease.OutQuad));
            }

            if (_victoryVfx != null)
            {
                // With the celebration the light opens with the panel (its own intro animates the rays from 0.1 s).
                _introSequence.Insert(_celebration != null ? 0.1f : 0.35f, Fade(_victoryVfx, 1f, _celebration != null ? 0.3f : 0.45f));
            }

            if (_celebration != null)
            {
                _celebration.Play();
            }

            if (_alien != null)
            {
                _alien.Play(); // ignored while it already plays: a re-show never restarts the cheer
            }

            _introSequence.Insert(0.55f, FadeIn(_levelText, 0.25f));
            _introSequence.Insert(0.70f, FadeIn(_resultText, 0.25f));

            float leaderTime = 0.85f;
            for (int i = 0; i < podiumSlots; i++)
            {
                RectTransform slot = _leaders.GetSlotRoot(i);
                if (slot == null || !slot.gameObject.activeSelf)
                {
                    continue;
                }

                // Gold lands first, then silver and bronze.
                _introSequence.Insert(leaderTime, slot.DOScale(1f, 0.3f).SetEase(Ease.OutBack));
                Tween fade = FadeInGroup(slot.gameObject, 0.2f);
                if (fade != null)
                {
                    _introSequence.Insert(leaderTime, fade);
                }

                leaderTime += 0.12f;
            }

            float rewardTime = 1.15f;
            float rewardScale = _rewardItemScale;
            foreach (RewardItem item in _rewardPool)
            {
                if (item.Root == null || !item.Root.activeSelf)
                {
                    continue;
                }

                _introSequence.Insert(rewardTime, item.Root.transform.DOScale(rewardScale * 1.15f, 0.16f).SetEase(Ease.OutQuad));
                _introSequence.Insert(rewardTime + 0.16f, item.Root.transform.DOScale(rewardScale, 0.10f).SetEase(Ease.OutQuad));
                rewardTime += 0.08f;
            }

            AppendCountUps(_introSequence, 1.15f);

            if (_nextButton != null)
            {
                _introSequence.Insert(Mathf.Max(1.8f, rewardTime + 0.15f),
                    _nextButton.transform.DOScale(1f, 0.28f).SetEase(Ease.OutBack));
            }

            _introSequence.OnComplete(EnableNext);
            _introSequence.OnKill(EnableNext); // a killed reveal (re-show, scene change) must not strand the button
        }

        private void EnableNext()
        {
            if (_nextButton == null || _nextRaised || !_resultShown)
            {
                return;
            }

            _nextButton.transform.localScale = Vector3.one;
            _nextButton.interactable = true;
            if (_celebration != null)
            {
                _celebration.SetNextReady();
            }
        }

        /// <summary>Coins and XP count up instead of appearing at their final value.</summary>
        private void AppendCountUps(Sequence sequence, float startTime)
        {
            IReadOnlyList<VictoryReward> rewards = Rewards;
            for (int i = 0; i < _rewardPool.Count && i < rewards.Count; i++)
            {
                TMP_Text label = _rewardPool[i].AmountText;
                VictoryReward reward = rewards[i];
                if (label == null || reward.Amount < 100)
                {
                    continue; // small counts read better as a plain number
                }

                // No "0" is written up front: the tile is still scaled to zero until its tween starts from 0.
                int shown = 0;
                sequence.Insert(startTime + i * 0.08f, DOTween.To(() => shown, value =>
                {
                    shown = value;
                    label.text = CurrencyFormatter.Format(shown);
                }, reward.Amount, CountUpDuration).SetEase(Ease.OutCubic));
            }
        }

        // ------------------------------------------------------------------------------------------------------------
        // Popups
        // ------------------------------------------------------------------------------------------------------------

        /// <summary>Display only: shows what the tile is. Never grants anything.</summary>
        private void OpenRewardDetail(int index)
        {
            IReadOnlyList<VictoryReward> rewards = Rewards;
            if (index < 0 || index >= rewards.Count)
            {
                return;
            }

            VictoryReward reward = rewards[index];
            VictoryRewardCatalog.Entry entry = GetEntry(reward.Type);

            if (_rewardPopupTitle != null)
            {
                _rewardPopupTitle.text = entry.DisplayName;
            }

            if (_rewardPopupDescription != null)
            {
                _rewardPopupDescription.text = entry.Description;
            }

            if (_rewardPopupAmount != null)
            {
                _rewardPopupAmount.text = CurrencyFormatter.Format(reward.Amount);
            }

            SetIcon(_rewardPopupIcon, entry.Icon);

            if (_rewardPopupHeader != null)
            {
                _rewardPopupHeader.color = entry.HeaderColor;
            }

            OpenPopup(_rewardPopup, _rewardPopupPanel);
        }

        private void CloseRewardDetail()
        {
            ClosePopup(_rewardPopup, _rewardPopupPanel);
        }

        /// <summary>Display only: the shared popup prints the frozen result; closing it returns to this panel.</summary>
        private void OpenStatistics()
        {
            if (_statisticsPopup != null && _result != null)
            {
                _statisticsPopup.Open(_result.DamageSources, _result.TotalDamage);
            }
        }

        /// <summary>Popups are never destroyed: they fade/scale in and out, and block the panel underneath while
        /// open (their own full-screen group takes the raycasts).</summary>
        private void OpenPopup(CanvasGroup group, RectTransform panel)
        {
            if (group == null)
            {
                return;
            }

            _popupTween?.Kill();
            group.gameObject.SetActive(true);
            group.alpha = 0f;
            group.blocksRaycasts = true;
            group.interactable = true;

            if (panel != null)
            {
                panel.localScale = Vector3.one * 0.85f;
                _popupTween = DOTween.Sequence().SetUpdate(true).SetLink(gameObject)
                    .Insert(0f, Fade(group, 1f, 0.15f))
                    .Insert(0f, panel.DOScale(1.05f, 0.16f).SetEase(Ease.OutBack))
                    .Insert(0.16f, panel.DOScale(1f, 0.09f));
                return;
            }

            _popupTween = Fade(group, 1f, 0.15f).SetUpdate(true).SetLink(gameObject);
        }

        private void ClosePopup(CanvasGroup group, RectTransform panel)
        {
            if (group == null)
            {
                return;
            }

            _popupTween?.Kill();
            group.blocksRaycasts = false;
            group.interactable = false;

            Sequence sequence = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
            sequence.Insert(0f, Fade(group, 0f, 0.15f));
            if (panel != null)
            {
                sequence.Insert(0f, panel.DOScale(0.9f, 0.15f).SetEase(Ease.InQuad));
            }

            sequence.OnComplete(() => group.gameObject.SetActive(false));
            _popupTween = sequence;
        }

        private static void HidePopupImmediate(CanvasGroup group)
        {
            if (group == null)
            {
                return;
            }

            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;
            group.gameObject.SetActive(false);
        }

        /// <summary>MISSIONS on the strip: same one-shot exit as Next (rewards were granted already), plus the intent.</summary>
        private void HandleMissionsClicked()
        {
            if (_nextRaised || !_resultShown)
            {
                return;
            }

            MissionsClicked?.Invoke();
            HandleNextClicked();
        }

        private void HandleNextClicked()
        {
            if (_nextRaised || !_resultShown)
            {
                return; // nothing to leave yet, or a second tap before the scene swaps
            }

            _nextRaised = true;
            if (_nextButton != null)
            {
                _nextButton.interactable = false; // one shot: the scene load follows
            }

            HidePopupImmediate(_rewardPopup);
            if (_statisticsPopup != null)
            {
                _statisticsPopup.HideImmediate();
            }

            if (_celebration != null)
            {
                _celebration.Stop(); // fireworks still flying are cleared before the scene changes
            }

            if (_alien != null)
            {
                _alien.Stop();
            }

            NextClicked?.Invoke();
        }

        private VictoryRewardCatalog.Entry GetEntry(VictoryRewardType type)
        {
            if (_rewardCatalog != null)
            {
                _rewardCatalog.TryGet(type, out VictoryRewardCatalog.Entry entry);
                return entry;
            }

            return new VictoryRewardCatalog.Entry
            {
                Type = type,
                DisplayName = type.ToString(),
                Description = string.Empty,
                HeaderColor = Color.white,
            };
        }

        // ------------------------------------------------------------------------------------------------------------

        /// <summary>DOTween's UI module shortcuts are not generated in this project, so alpha tweens go through
        /// DOTween.To like the rest of the codebase.</summary>
        private static Tween Fade(CanvasGroup group, float target, float duration)
        {
            return DOTween.To(() => group.alpha, value => group.alpha = value, target, duration);
        }

        private static void SetAlpha(TMP_Text text, float alpha)
        {
            if (text != null)
            {
                text.alpha = alpha;
            }
        }

        private static Tween FadeIn(TMP_Text text, float duration)
        {
            return text != null ? DOTween.To(() => text.alpha, value => text.alpha = value, 1f, duration) : null;
        }

        private static void SetScale(GameObject target, Vector3 scale)
        {
            if (target != null)
            {
                target.transform.localScale = scale;
            }
        }

        private static void SetGroupAlpha(GameObject target, float alpha)
        {
            if (target == null)
            {
                return;
            }

            var group = target.GetComponent<CanvasGroup>();
            if (group != null)
            {
                group.alpha = alpha;
            }
        }

        private static Tween FadeInGroup(GameObject target, float duration)
        {
            if (target == null)
            {
                return null;
            }

            var group = target.GetComponent<CanvasGroup>();
            return group != null ? Fade(group, 1f, duration) : null;
        }

#if UNITY_EDITOR
        /// <summary>Editor-only layout preview with sample numbers, so the panel can be checked without finishing a
        /// level. Never compiled into a build, and never used by the game flow (which always passes the real
        /// result).</summary>
        [ContextMenu("Debug Show Victory (layout preview)")]
        private void DebugShowVictory()
        {
            gameObject.SetActive(true);
            var rewards = new List<VictoryReward>
            {
                new VictoryReward(VictoryRewardType.Coins, 5800),
                new VictoryReward(VictoryRewardType.Experience, 3000),
                new VictoryReward(VictoryRewardType.UfoBaseCard, 5),
                new VictoryReward(VictoryRewardType.BlasterCard, 10),
                new VictoryReward(VictoryRewardType.FrostCard, 20),
                new VictoryReward(VictoryRewardType.MortarCard, 10),
                new VictoryReward(VictoryRewardType.TeslaCard, 5),
                new VictoryReward(VictoryRewardType.ReactorBlueprint, 1),
                new VictoryReward(VictoryRewardType.AntiGravityBlueprint, 3),
            };

            var damage = new List<DamageResultEntry>
            {
                new DamageResultEntry("Blaster", null, 6400f, 1, 3),
                new DamageResultEntry("Mortar", null, 4500f, 2, 3),
                new DamageResultEntry("Frost", null, 1500f, 1, 3),
            };

            Show(new LevelVictoryResult("level_debug", "CAMPAIGN LEVEL 1", 2, false, 13, 20, rewards, damage, 12400f, true));
        }

        /// <summary>Editor-only defeat preview: no rewards, two damage sources, base at 0%.</summary>
        [ContextMenu("Debug Show Defeat (layout preview)")]
        private void DebugShowDefeat()
        {
            gameObject.SetActive(true);
            var damage = new List<DamageResultEntry>
            {
                new DamageResultEntry("Mortar", null, 99800f, 1, 3),
                new DamageResultEntry("UFO", null, 9200f),
            };

            Show(new LevelVictoryResult("level_debug", "CAMPAIGN LEVEL 7", 0, false, 0, 20,
                new List<VictoryReward>(), damage, 109000f, true, isDefeat: true));
        }
#endif

        private void OnDestroy()
        {
            _introSequence?.Kill();
            _popupTween?.Kill();
        }
    }
}
