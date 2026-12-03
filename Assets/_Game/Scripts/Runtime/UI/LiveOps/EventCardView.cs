using System;
using AlienDefense.LiveOps;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.LiveOps
{
    /// <summary>One event card of the Event Center list (pooled by EventCenterView): art, accent frame, title, category chip,
    /// countdown, attempts, energy cost, best score, state badge (LIVE / SOON / CLAIM / LOCKED / DONE). Only shows server data.</summary>
    public sealed class EventCardView : MonoBehaviour
    {
        [SerializeField] private Button _button;
        [SerializeField] private Image _art;
        [SerializeField] private Image _accent;
        [SerializeField] private TextMeshProUGUI _title;
        [SerializeField] private TextMeshProUGUI _category;
        [SerializeField] private TextMeshProUGUI _countdown;
        [SerializeField] private TextMeshProUGUI _attempts;
        [SerializeField] private TextMeshProUGUI _cost;
        [SerializeField] private TextMeshProUGUI _best;
        [SerializeField] private TextMeshProUGUI _state;
        [SerializeField] private Image _stateBackground;
        [SerializeField] private GameObject _claimDot;
        [SerializeField] private GameObject _lockIcon;

        public event Action<EventCardView> Clicked;
        public string InstanceId { get; private set; }

        private void Awake()
        {
            if (_button != null) _button.onClick.AddListener(() => Clicked?.Invoke(this));
        }

        public void Bind(EventDto e, GameModeDefinition mode, bool locked, string lockText, string countdown, bool claimable)
        {
            InstanceId = e.instanceId;
            if (_title != null)
            {
                _title.richText = false;
                _title.text = string.IsNullOrEmpty(e.title) ? mode != null ? mode.Title : e.modeId : e.title;
            }

            if (_category != null) _category.text = CategoryLabel(e.category);
            if (_art != null)
            {
                _art.sprite = mode != null && mode.CardArt != null ? mode.CardArt : _art.sprite;
                _art.preserveAspect = true;
            }

            if (_accent != null && mode != null) _accent.color = mode.Accent;
            if (_countdown != null) _countdown.text = countdown;
            if (_attempts != null) _attempts.text = e.state == "active" ? e.attemptsLeft + "/" + e.attemptsPerDay + " TRIES" : string.Empty;
            if (_cost != null) _cost.text = e.energyCost > 0 ? e.energyCost.ToString() : "FREE";
            if (_best != null) _best.text = e.best > 0 ? "BEST " + e.best.ToString("N0") : string.Empty;
            string state;
            Color color;
            if (locked) { state = lockText; color = new Color(0.45f, 0.5f, 0.62f); }
            else if (claimable) { state = "CLAIM"; color = new Color(1f, 0.78f, 0.18f); }
            else if (e.state == "active") { state = e.attemptsLeft > 0 ? "LIVE" : "NO TRIES"; color = e.attemptsLeft > 0 ? new Color(0.3f, 0.92f, 0.45f) : new Color(0.55f, 0.6f, 0.7f); }
            else if (e.state == "upcoming") { state = "SOON"; color = new Color(0.4f, 0.72f, 1f); }
            else if (e.state == "completed") { state = "DONE"; color = new Color(0.55f, 0.6f, 0.7f); }
            else { state = "ENDED"; color = new Color(0.55f, 0.6f, 0.7f); }
            if (_state != null) _state.text = state;
            if (_stateBackground != null) _stateBackground.color = color;
            if (_claimDot != null) _claimDot.SetActive(claimable && !locked);
            if (_lockIcon != null) _lockIcon.SetActive(locked);
        }

        public void SetCountdown(string text)
        {
            if (_countdown != null) _countdown.text = text;
        }

        public static string CategoryLabel(string category)
        {
            switch (category)
            {
                case "daily": return "DAILY";
                case "weekly": return "WEEKLY";
                case "weekend": return "WEEKEND";
                default: return "SPECIAL";
            }
        }
    }
}
