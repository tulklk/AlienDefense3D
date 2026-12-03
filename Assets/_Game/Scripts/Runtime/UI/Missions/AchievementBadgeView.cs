using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Missions
{
    /// <summary>One Galactic Honor in the collection grid: tier frame + unique emblem, name, current tier, four tier
    /// pips (unlocked tiers lit), progress to the next tier and a pulsing glow when a tier is ready to claim.</summary>
    public sealed class AchievementBadgeView : MonoBehaviour
    {
        [SerializeField] private Button _button;
        [SerializeField] private Image _frame;
        [SerializeField] private Image _emblem;
        [SerializeField] private TMP_Text _name;
        [SerializeField] private TMP_Text _tier;
        [SerializeField] private Image[] _pips = Array.Empty<Image>();
        [SerializeField] private RectTransform _progressFill;
        [SerializeField] private TMP_Text _progressText;
        [SerializeField] private Image _readyGlow;
        [SerializeField] private GameObject _readyBadge;

        private string _group;
        private bool _ready;
        private float _t;

        public event Action<string> Clicked;

        private void Awake()
        {
            if (_button != null) _button.onClick.AddListener(() => { if (!string.IsNullOrEmpty(_group)) Clicked?.Invoke(_group); });
        }

        public void Bind(string group, string name, string tierLabel, Sprite frame, Sprite emblem, bool anyUnlocked, int tiersUnlocked, int tiersTotal,
            float progress01, string progressText, bool ready, Color tierColor)
        {
            _group = group;
            _ready = ready;
            if (_name != null) _name.text = name;
            if (_tier != null)
            {
                _tier.text = tierLabel;
                _tier.color = tierColor;
            }

            if (_frame != null) _frame.sprite = frame;
            if (_emblem != null)
            {
                _emblem.enabled = emblem != null; // complete official badge = one image, no emblem on top (pooled tiles reset)
                _emblem.sprite = emblem;
                _emblem.color = anyUnlocked || ready ? Color.white : new Color(0.64f, 0.7f, 0.82f, 0.92f); // locked: muted but recognisable
            }

            for (int i = 0; i < _pips.Length; i++)
            {
                if (_pips[i] == null) continue;
                _pips[i].gameObject.SetActive(i < tiersTotal);
                _pips[i].color = i < tiersUnlocked ? tierColor : new Color(1f, 1f, 1f, 0.18f);
            }

            if (_progressFill != null) _progressFill.anchorMax = new Vector2(Mathf.Clamp01(progress01), 1f);
            if (_progressText != null) _progressText.text = progressText;
            if (_readyGlow != null) _readyGlow.gameObject.SetActive(ready);
            if (_readyBadge != null) _readyBadge.SetActive(ready);
        }

        private void Update()
        {
            if (!_ready || _readyGlow == null) return;
            _t += Time.unscaledDeltaTime;
            Color c = _readyGlow.color;
            c.a = 0.35f + 0.3f * Mathf.Sin(_t * 4f);
            _readyGlow.color = c;
        }
    }
}
