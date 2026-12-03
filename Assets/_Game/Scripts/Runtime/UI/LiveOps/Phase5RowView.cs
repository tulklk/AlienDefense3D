using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.LiveOps
{
    /// <summary>Pooled list row: icon, title, subtitle, value, up to two actions, optional progress bar. Texts from other players are
    /// shown with rich text OFF.</summary>
    public sealed class Phase5RowView : MonoBehaviour
    {
        [SerializeField] private Image _background;
        [SerializeField] private Image _icon;
        [SerializeField] private TextMeshProUGUI _title;
        [SerializeField] private TextMeshProUGUI _subtitle;
        [SerializeField] private TextMeshProUGUI _value;
        [SerializeField] private Button _primary;
        [SerializeField] private TextMeshProUGUI _primaryLabel;
        [SerializeField] private Button _secondary;
        [SerializeField] private TextMeshProUGUI _secondaryLabel;
        [SerializeField] private GameObject _progressRoot;
        [SerializeField] private Image _progressFill;

        private string _key;
        public event Action<string> PrimaryClicked;
        public event Action<string> SecondaryClicked;

        private void Awake()
        {
            if (_primary != null) _primary.onClick.AddListener(() => PrimaryClicked?.Invoke(_key));
            if (_secondary != null) _secondary.onClick.AddListener(() => SecondaryClicked?.Invoke(_key));
        }

        public void Bind(Phase5Row row)
        {
            _key = row.Key;
            if (_icon != null)
            {
                _icon.gameObject.SetActive(row.Icon != null);
                _icon.sprite = row.Icon;
                _icon.preserveAspect = true;
            }

            Set(_title, row.Title);
            Set(_subtitle, row.Subtitle);
            Set(_value, row.Value);
            if (_primary != null)
            {
                _primary.gameObject.SetActive(!string.IsNullOrEmpty(row.Primary));
                _primary.interactable = row.PrimaryEnabled;
                if (_primaryLabel != null) _primaryLabel.text = row.Primary ?? string.Empty;
            }

            if (_secondary != null)
            {
                _secondary.gameObject.SetActive(!string.IsNullOrEmpty(row.Secondary));
                if (_secondaryLabel != null) _secondaryLabel.text = row.Secondary ?? string.Empty;
            }

            if (_progressRoot != null) _progressRoot.SetActive(row.Progress >= 0f);
            if (_progressFill != null && row.Progress >= 0f) _progressFill.fillAmount = Mathf.Clamp01(row.Progress);
            if (_background != null) _background.color = row.Highlight ? new Color(1f, 0.93f, 0.6f, 1f) : Color.white;
        }

        private static void Set(TextMeshProUGUI t, string s)
        {
            if (t == null) return;
            t.richText = false;
            t.text = s ?? string.Empty;
            t.gameObject.SetActive(!string.IsNullOrEmpty(s));
        }
    }
}
