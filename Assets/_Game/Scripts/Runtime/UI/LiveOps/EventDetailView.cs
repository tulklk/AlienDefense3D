using System;
using AlienDefense.LiveOps;
using AlienDefense.UI.Social;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.LiveOps
{
    /// <summary>Event detail overlay: art, title, description, rules, today's modifiers, difficulty chips, energy cost, attempts,
    /// best score, reward previews (completion / first clear / milestones with reached + claimed state) and START / CLAIM. Pure
    /// view; every number comes from the server event (EventDto) or the local mode description (rules text only).</summary>
    public sealed class EventDetailView : MonoBehaviour
    {
        [SerializeField] private GameObject _root;
        [SerializeField] private SocialFade _fade;
        [SerializeField] private Button _closeButton;
        [SerializeField] private Button _backdrop;
        [SerializeField] private Image _art;
        [SerializeField] private Image _accent;
        [SerializeField] private TextMeshProUGUI _title;
        [SerializeField] private TextMeshProUGUI _category;
        [SerializeField] private TextMeshProUGUI _countdown;
        [SerializeField] private TextMeshProUGUI _description;
        [SerializeField] private TextMeshProUGUI _rules;
        [SerializeField] private TextMeshProUGUI _rewards;
        [SerializeField] private TextMeshProUGUI _attempts;
        [SerializeField] private TextMeshProUGUI _best;
        [SerializeField] private Button[] _difficultyButtons = Array.Empty<Button>();
        [SerializeField] private Image[] _difficultyBackgrounds = Array.Empty<Image>();
        [SerializeField] private Button _startButton;
        [SerializeField] private TextMeshProUGUI _startLabel;
        [SerializeField] private TextMeshProUGUI _costLabel;
        [SerializeField] private Button _claimButton;
        [SerializeField] private TextMeshProUGUI _claimLabel;
        [SerializeField] private TextMeshProUGUI _message;
        [SerializeField] private GameObject _spinner;

        public event Action CloseClicked;
        public event Action StartClicked;
        public event Action ClaimClicked;
        public event Action<ModeDifficulty> DifficultyClicked;

        public bool IsOpen => _root != null && _root.activeSelf;

        private void Awake()
        {
            if (_closeButton != null) _closeButton.onClick.AddListener(() => CloseClicked?.Invoke());
            if (_backdrop != null) _backdrop.onClick.AddListener(() => CloseClicked?.Invoke());
            if (_startButton != null) _startButton.onClick.AddListener(() => StartClicked?.Invoke());
            if (_claimButton != null) _claimButton.onClick.AddListener(() => ClaimClicked?.Invoke());
            for (int i = 0; i < _difficultyButtons.Length; i++)
            {
                var d = (ModeDifficulty)i;
                if (_difficultyButtons[i] != null) _difficultyButtons[i].onClick.AddListener(() => DifficultyClicked?.Invoke(d));
            }
        }

        public void SetOpen(bool open)
        {
            if (_root == null) return;
            _root.SetActive(open);
            if (open) _fade?.Play();
        }

        public void Bind(EventDto e, GameModeDefinition mode, string description, string rules, string rewards, string countdown)
        {
            if (_title != null)
            {
                _title.richText = false;
                _title.text = string.IsNullOrEmpty(e.title) ? mode != null ? mode.Title : e.modeId : e.title;
            }

            if (_category != null) _category.text = EventCardView.CategoryLabel(e.category);
            if (_countdown != null) _countdown.text = countdown;
            if (_description != null) _description.text = description;
            if (_rules != null) _rules.text = rules;
            if (_rewards != null) _rewards.text = rewards;
            if (_attempts != null) _attempts.text = "Tries left today: " + e.attemptsLeft + "/" + e.attemptsPerDay;
            if (_best != null) _best.text = e.best > 0 ? "Your best: " + e.best.ToString("N0") + (e.bestWave > 0 ? "  (wave " + e.bestWave + ")" : string.Empty) : "No score yet";
            if (_art != null && mode != null && mode.CardArt != null)
            {
                _art.sprite = mode.CardArt;
                _art.preserveAspect = true;
            }

            if (_accent != null && mode != null) _accent.color = mode.Accent;
        }

        public void SetCountdown(string text)
        {
            if (_countdown != null) _countdown.text = text;
        }

        public void SetDifficulties(bool[] available, ModeDifficulty selected)
        {
            for (int i = 0; i < _difficultyButtons.Length; i++)
            {
                bool on = available != null && i < available.Length && available[i];
                if (_difficultyButtons[i] != null) _difficultyButtons[i].gameObject.SetActive(on);
                if (_difficultyBackgrounds.Length > i && _difficultyBackgrounds[i] != null)
                {
                    _difficultyBackgrounds[i].color = (int)selected == i ? Color.white : new Color(0.55f, 0.62f, 0.75f, 0.85f);
                }
            }
        }

        public void SetStart(bool visible, bool interactable, string label, int energyCost)
        {
            if (_startButton != null)
            {
                _startButton.gameObject.SetActive(visible);
                _startButton.interactable = interactable;
            }

            if (_startLabel != null) _startLabel.text = label;
            if (_costLabel != null) _costLabel.text = energyCost > 0 ? energyCost.ToString() : "FREE";
        }

        public void SetClaim(bool visible, string label)
        {
            if (_claimButton != null) _claimButton.gameObject.SetActive(visible);
            if (_claimLabel != null) _claimLabel.text = label;
        }

        public void SetMessage(string text, bool busy)
        {
            if (_message != null) _message.text = text ?? string.Empty;
            if (_spinner != null) _spinner.SetActive(busy);
        }
    }
}
