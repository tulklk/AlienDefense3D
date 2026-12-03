using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Leaderboard
{
    /// <summary>Personal Records hero card: avatar, nickname (+ edit), public / private pill, campaign score, highest
    /// level cleared, perfect clears and best performance. Tapping opens the commander profile.</summary>
    public sealed class CommanderCardView : MonoBehaviour
    {
        [SerializeField] private Button _button;
        [SerializeField] private Button _editButton;
        [SerializeField] private Image _avatar;
        [SerializeField] private TMP_Text _name;
        [SerializeField] private TMP_Text _visibility;
        [SerializeField] private Image _visibilityDot;
        [SerializeField] private TMP_Text _score;
        [SerializeField] private TMP_Text _scoreLabel;
        [SerializeField] private TMP_Text _level;
        [SerializeField] private TMP_Text _perfect;
        [SerializeField] private TMP_Text _best;
        [SerializeField] private RectTransform _ring;

        private float _t;

        public event Action Clicked;
        public event Action EditClicked;

        private void Awake()
        {
            if (_button != null) _button.onClick.AddListener(() => Clicked?.Invoke());
            if (_editButton != null) _editButton.onClick.AddListener(() => EditClicked?.Invoke());
        }

        public void Bind(Sprite avatar, string name, string visibility, bool isPublic, string scoreLabel, int score, string level, string perfect, string best)
        {
            if (_avatar != null) _avatar.sprite = avatar;
            if (_name != null) _name.text = name;
            if (_visibility != null) _visibility.text = visibility;
            if (_visibilityDot != null) _visibilityDot.color = isPublic ? new Color(0.22f, 0.95f, 0.32f) : new Color(1f, 0.35f, 0.42f);
            if (_scoreLabel != null) _scoreLabel.text = scoreLabel;
            if (_score != null) _score.text = score.ToString("N0");
            if (_level != null) _level.text = level;
            if (_perfect != null) _perfect.text = perfect;
            if (_best != null) _best.text = best;
        }

        private void Update()
        {
            if (_ring == null) return;
            _t += Time.unscaledDeltaTime;
            _ring.localRotation = Quaternion.Euler(0f, 0f, -_t * 30f);
        }
    }
}
