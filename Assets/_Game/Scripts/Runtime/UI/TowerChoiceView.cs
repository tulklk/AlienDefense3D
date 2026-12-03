using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI
{
    /// <summary>Pure display for the "Choose Tower" bottom sheet shown after a successful build channel (see
    /// PlayerBuildNodeProximityController): up to three TowerChoiceCardView slots side by side, the Refresh button and
    /// the Gem total. No business logic - it never decides which towers to offer, never spends Energy or builds; see
    /// TowerChoicePresenter.
    ///
    /// The three cards are fixed instances that get rebound on every deal (no Instantiate / Destroy). Each card's
    /// button listener is added once in Awake. While a pick or a reroll animates, taps are ignored, so one tap can
    /// never build twice or reroll on top of a reroll.</summary>
    public sealed class TowerChoiceView : MonoBehaviour
    {
        [SerializeField]
        private GameObject _root;

        [SerializeField]
        [Tooltip("The card slots, left to right. Built by AlienDefense/Setup/HUD/Build Tower Choice Cards.")]
        private TowerChoiceCardView[] _cards = new TowerChoiceCardView[3];

        [SerializeField]
        [Tooltip("Optional - the green Refresh button (reroll).")]
        private Button _rerollButton;

        [SerializeField]
        private bool _showRerollButton = true;

        [Header("Energy (buying towers)")]
        [SerializeField]
        [Tooltip("\"Available ⚡ 13\" above the cards.")]
        private TMP_Text _energyText;

        [SerializeField]
        [Tooltip("Small line under it: \"Node 10 + Bag 3 (Bag max 10)\".")]
        private TMP_Text _energyDetailText;

        [SerializeField]
        [Tooltip("Optional. Closes the panel without building; the node keeps its Energy for a stronger tower later.")]
        private Button _closeButton;

        [SerializeField]
        [Tooltip("Optional. Short message above the cards (\"Need 4 more Energy\").")]
        private CanvasGroup _toastGroup;

        [SerializeField]
        private TMP_Text _toastText;

        [SerializeField, Range(0.6f, 2.5f)]
        private float _toastDuration = 1.3f;

        [SerializeField]
        [Tooltip("Optional. One-time explanation bubble (title, body, GOT IT).")]
        private GameObject _tutorialRoot;

        [SerializeField]
        private TMP_Text _tutorialTitle;

        [SerializeField]
        private TMP_Text _tutorialBody;

        [SerializeField]
        private Button _tutorialButton;

        [Header("Gems")]
        [SerializeField]
        [Tooltip("Optional. The player's saved Gem total shown on the bar above the sheet.")]
        private TMP_Text _gemText;

        [Header("Animation")]
        [SerializeField]
        [Tooltip("Optional. The bottom sheet that slides up; leave empty for no animation.")]
        private RectTransform _panelRect;

        [SerializeField]
        [Tooltip("Optional. Faded in with the slide.")]
        private CanvasGroup _panelGroup;

        [SerializeField, Range(0f, 240f)]
        private float _slideDistance = 110f;

        [SerializeField, Range(0.05f, 0.6f)]
        private float _openDuration = 0.24f;

        [SerializeField, Range(0.05f, 0.4f)]
        private float _closeDuration = 0.16f;

        [SerializeField, Range(0.05f, 0.3f)]
        [Tooltip("Card pop when a tower is picked, before the panel closes.")]
        private float _selectDuration = 0.18f;

        [SerializeField, Range(0.05f, 0.3f)]
        [Tooltip("Reroll: old cards fade out...")]
        private float _rerollOutDuration = 0.13f;

        [SerializeField, Range(0.05f, 0.4f)]
        [Tooltip("...then the new ones pop in.")]
        private float _cardInDuration = 0.2f;

        [SerializeField, Range(0f, 0.1f)]
        private float _cardStagger = 0.05f;

        public event Action<int> CardClicked;

        /// <summary>Raised by the Refresh button; the presenter decides what refreshing means.</summary>
        public event Action RerollClicked;

        /// <summary>Raised by the close (Continue) button.</summary>
        public event Action CloseClicked;

        private Tween _toastTween;
        private Action _tutorialClosed;

        private Tween _panelTween;
        private Tween _flowTween;
        private float _panelRestY;
        private bool _panelRestCaptured;
        private bool _busy;

        /// <summary>How many tower cards the panel can show at once.</summary>
        public int SlotCount => _cards != null ? _cards.Length : 0;

        private void Awake()
        {
            for (int i = 0; i < SlotCount; i++)
            {
                if (_cards[i] == null || _cards[i].Button == null)
                {
                    continue;
                }

                int capturedIndex = i;
                _cards[i].Button.onClick.AddListener(() => HandleCardButton(capturedIndex));
            }

            if (_rerollButton != null)
            {
                _rerollButton.gameObject.SetActive(_showRerollButton);
                _rerollButton.onClick.AddListener(HandleRerollButton);
            }

            if (_closeButton != null)
            {
                _closeButton.onClick.AddListener(HandleCloseButton);
            }

            if (_tutorialButton != null)
            {
                _tutorialButton.onClick.AddListener(HandleTutorialButton);
            }

            HideToastNow();
            if (_tutorialRoot != null)
            {
                _tutorialRoot.SetActive(false);
            }

            CapturePanelRest();
        }

        private void HandleCloseButton()
        {
            if (!_busy && !IsTutorialShowing)
            {
                CloseClicked?.Invoke();
            }
        }

        private void HandleTutorialButton()
        {
            if (_tutorialRoot != null)
            {
                _tutorialRoot.SetActive(false);
            }

            Action closed = _tutorialClosed;
            _tutorialClosed = null;
            closed?.Invoke();
        }

        private bool IsTutorialShowing => _tutorialRoot != null && _tutorialRoot.activeSelf;

        /// <summary>"Available ⚡ 13" and "Node 10 + Bag 3".</summary>
        public void SetEnergySummary(string main, string detail)
        {
            if (_energyText != null)
            {
                _energyText.text = main;
            }

            if (_energyDetailText != null)
            {
                _energyDetailText.text = detail;
            }
        }

        /// <summary>Short message above the cards for Toast Duration; a new one replaces the current one.</summary>
        public void ShowToast(string message)
        {
            if (_toastGroup == null || _toastText == null)
            {
                return;
            }

            _toastTween?.Kill();
            _toastText.text = message;
            _toastGroup.gameObject.SetActive(true);
            _toastGroup.alpha = 0f;
            Transform t = _toastGroup.transform;
            t.localScale = Vector3.one * 0.9f;
            Sequence s = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
            s.Append(DOTween.To(() => _toastGroup.alpha, a => _toastGroup.alpha = a, 1f, 0.12f));
            s.Join(t.DOScale(1f, 0.15f).SetEase(Ease.OutBack));
            s.AppendInterval(_toastDuration);
            s.Append(DOTween.To(() => _toastGroup.alpha, a => _toastGroup.alpha = a, 0f, 0.25f));
            s.OnComplete(HideToastNow);
            _toastTween = s;
        }

        private void HideToastNow()
        {
            _toastTween?.Kill();
            _toastTween = null;
            if (_toastGroup != null)
            {
                _toastGroup.alpha = 0f;
                _toastGroup.gameObject.SetActive(false);
            }
        }

        /// <summary>One-time bubble over the cards; <paramref name="onClosed"/> runs when GOT IT is tapped.</summary>
        public void ShowTutorial(string title, string body, Action onClosed)
        {
            if (_tutorialRoot == null)
            {
                onClosed?.Invoke();
                return;
            }

            if (_tutorialTitle != null)
            {
                _tutorialTitle.text = title;
            }

            if (_tutorialBody != null)
            {
                _tutorialBody.text = body;
            }

            _tutorialClosed = onClosed;
            _tutorialRoot.SetActive(true);
            _tutorialRoot.transform.localScale = Vector3.one * 0.85f;
            _tutorialRoot.transform.DOScale(1f, 0.2f).SetEase(Ease.OutBack).SetUpdate(true).SetLink(_tutorialRoot);
        }

        /// <summary>Tap feedback on a card that cannot be built.</summary>
        public void PlayCardDenied(int index)
        {
            if (index >= 0 && index < SlotCount && _cards[index] != null)
            {
                _cards[index].PlayDenied();
            }
        }

        /// <summary>Re-binds the cards in place (Energy changed while the panel is open, no deal); a card that just
        /// became affordable flashes.</summary>
        public void UpdateCards(TowerChoiceCardData[] cards)
        {
            for (int i = 0; i < SlotCount && cards != null && i < cards.Length; i++)
            {
                TowerChoiceCardView card = _cards[i];
                if (card == null || !card.gameObject.activeSelf || cards[i].IsEmpty)
                {
                    continue;
                }

                bool wasReady = card.State == TowerAffordability.Affordable;
                card.Bind(cards[i]);
                if (!wasReady && cards[i].Affordable)
                {
                    card.PlayBecameReady();
                }
            }
        }

        private void HandleCardButton(int index)
        {
            if (!_busy && !IsTutorialShowing)
            {
                CardClicked?.Invoke(index);
            }
        }

        private void HandleRerollButton()
        {
            if (!_busy && !IsTutorialShowing)
            {
                RerollClicked?.Invoke();
            }
        }

        /// <summary>Opens the sheet with these cards (slots past the array, or empty entries, are hidden).</summary>
        public void Show(TowerChoiceCardData[] cards)
        {
            if (_root != null)
            {
                _root.SetActive(true);
            }

            KillFlow();
            BindAll(cards);
            PlayCardsIn();
            PlayOpen();
        }

        /// <summary>Reroll: the current cards fade out, get the new towers, and pop back in.</summary>
        public void ShowRerolled(TowerChoiceCardData[] cards)
        {
            KillFlow();
            _busy = true;
            Sequence sequence = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
            for (int i = 0; i < SlotCount; i++)
            {
                if (_cards[i] != null && _cards[i].gameObject.activeSelf)
                {
                    sequence.Join(_cards[i].PlayOut(_rerollOutDuration));
                }
            }

            sequence.OnComplete(() =>
            {
                BindAll(cards);
                PlayCardsIn();
                _busy = false;
            });
            _flowTween = sequence;
        }

        /// <summary>Plays the pick feedback on one card, then calls <paramref name="onComplete"/>. Taps are ignored
        /// meanwhile.</summary>
        public void PlayChosen(int index, Action onComplete)
        {
            KillFlow();
            _busy = true;
            TowerChoiceCardView card = index >= 0 && index < SlotCount ? _cards[index] : null;
            if (card == null || !gameObject.activeInHierarchy)
            {
                _busy = false;
                onComplete?.Invoke();
                return;
            }

            card.PlaySelect(_selectDuration);
            _flowTween = DOVirtual.DelayedCall(_selectDuration, () =>
            {
                _busy = false;
                onComplete?.Invoke();
            }).SetUpdate(true).SetLink(gameObject);
        }

        private void BindAll(TowerChoiceCardData[] cards)
        {
            for (int i = 0; i < SlotCount; i++)
            {
                TowerChoiceCardView card = _cards[i];
                if (card == null)
                {
                    continue;
                }

                if (cards != null && i < cards.Length && !cards[i].IsEmpty)
                {
                    card.Bind(cards[i]);
                }
                else
                {
                    card.Clear();
                }
            }
        }

        private void PlayCardsIn()
        {
            int shown = 0;
            for (int i = 0; i < SlotCount; i++)
            {
                if (_cards[i] != null && _cards[i].gameObject.activeSelf)
                {
                    _cards[i].PlayIn(_cardInDuration, _cardStagger * shown++);
                }
            }
        }

        /// <summary>The Gem total on the top bar, already formatted by the caller.</summary>
        public void SetGems(string formattedAmount)
        {
            if (_gemText != null)
            {
                _gemText.text = formattedAmount;
            }
        }

        public void Hide()
        {
            KillFlow();
            _busy = false;
            HideToastNow();
            if (_tutorialRoot != null)
            {
                _tutorialRoot.SetActive(false);
            }
            if (_root == null || !_root.activeSelf)
            {
                return;
            }

            if (_panelRect == null || _closeDuration <= 0f || !gameObject.activeInHierarchy)
            {
                KillPanelTween();
                RestorePanel();
                _root.SetActive(false);
                return;
            }

            // Scaled time is paused while a choice is pending (GameSpeed), so the panel animates unscaled.
            KillPanelTween();
            Sequence sequence = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
            sequence.Join(PanelSlide(_panelRestY - _slideDistance * 0.75f, _closeDuration).SetEase(Ease.InQuad));
            if (_panelGroup != null)
            {
                sequence.Join(DOTween.To(() => _panelGroup.alpha, value => _panelGroup.alpha = value, 0f, _closeDuration));
            }

            sequence.OnComplete(() =>
            {
                RestorePanel();
                _root.SetActive(false);
            });
            _panelTween = sequence;
        }

        /// <summary>Slides the sheet up from just below its resting place and fades it in.</summary>
        private void PlayOpen()
        {
            if (_panelRect == null)
            {
                return;
            }

            CapturePanelRest();
            KillPanelTween();

            _panelRect.anchoredPosition = new Vector2(_panelRect.anchoredPosition.x, _panelRestY - _slideDistance);
            if (_panelGroup != null)
            {
                _panelGroup.alpha = 0f;
            }

            Sequence sequence = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
            sequence.Join(PanelSlide(_panelRestY, _openDuration).SetEase(Ease.OutCubic));
            if (_panelGroup != null)
            {
                sequence.Join(DOTween.To(() => _panelGroup.alpha, value => _panelGroup.alpha = value, 1f, _openDuration));
            }

            _panelTween = sequence;
        }

        /// <summary>DOTween's UI module shortcuts are not generated in this project, so the slide goes through
        /// DOTween.To on the anchored position, like the rest of the codebase.</summary>
        private Tween PanelSlide(float targetY, float duration)
        {
            return DOTween.To(() => _panelRect.anchoredPosition.y,
                value => _panelRect.anchoredPosition = new Vector2(_panelRect.anchoredPosition.x, value),
                targetY, duration);
        }

        private void CapturePanelRest()
        {
            if (_panelRestCaptured || _panelRect == null)
            {
                return;
            }

            _panelRestY = _panelRect.anchoredPosition.y;
            _panelRestCaptured = true;
        }

        private void RestorePanel()
        {
            if (_panelRect != null && _panelRestCaptured)
            {
                _panelRect.anchoredPosition = new Vector2(_panelRect.anchoredPosition.x, _panelRestY);
            }

            if (_panelGroup != null)
            {
                _panelGroup.alpha = 1f;
            }
        }

        private void KillPanelTween()
        {
            _panelTween?.Kill();
            _panelTween = null;
        }

        private void KillFlow()
        {
            _flowTween?.Kill();
            _flowTween = null;
        }

        private void OnDestroy()
        {
            KillPanelTween();
            KillFlow();
            for (int i = 0; i < SlotCount; i++)
            {
                if (_cards[i] != null && _cards[i].Button != null)
                {
                    _cards[i].Button.onClick.RemoveAllListeners();
                }
            }

            _rerollButton?.onClick.RemoveAllListeners();
            _closeButton?.onClick.RemoveAllListeners();
            _tutorialButton?.onClick.RemoveAllListeners();
            _toastTween?.Kill();
        }
    }
}
