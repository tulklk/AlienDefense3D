using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Leaderboard
{
    /// <summary>One pooled line of the alliance list (section header or commander with up to two buttons).</summary>
    public sealed class AllianceRowView : MonoBehaviour
    {
        [SerializeField] private Image _background;
        [SerializeField] private TMP_Text _name;
        [SerializeField] private TMP_Text _detail;
        [SerializeField] private TMP_Text _header;
        [SerializeField] private Button _primary;
        [SerializeField] private TMP_Text _primaryLabel;
        [SerializeField] private Button _secondary;
        [SerializeField] private TMP_Text _secondaryLabel;
        [Tooltip("Section header rows use this height (0 = same as the card rows).")]
        [SerializeField] private float _headerHeight;

        private Action _onPrimary;
        private Action _onSecondary;
        private float _cardHeight;

        private void Awake()
        {
            if (_primary != null) _primary.onClick.AddListener(() => _onPrimary?.Invoke());
            if (_secondary != null) _secondary.onClick.AddListener(() => _onSecondary?.Invoke());
        }

        public void Bind(AllianceRowModel model)
        {
            _onPrimary = model.Primary;
            _onSecondary = model.Secondary;
            if (_background != null) _background.enabled = !model.IsHeader;
            if (_headerHeight > 0f && GetComponent<LayoutElement>() is LayoutElement le)
            {
                if (_cardHeight <= 0f) _cardHeight = le.preferredHeight; // the built card height, read once
                le.minHeight = le.preferredHeight = model.IsHeader ? _headerHeight : _cardHeight;
            }

            if (_header != null)
            {
                _header.gameObject.SetActive(model.IsHeader);
                _header.text = model.IsHeader ? model.Name : string.Empty;
            }

            if (_name != null)
            {
                _name.gameObject.SetActive(!model.IsHeader);
                _name.text = model.Name;
            }

            if (_detail != null)
            {
                _detail.gameObject.SetActive(!model.IsHeader && !string.IsNullOrEmpty(model.Detail));
                _detail.text = model.Detail;
            }

            SetButton(_primary, _primaryLabel, model.IsHeader ? null : model.PrimaryLabel, model.Primary);
            SetButton(_secondary, _secondaryLabel, model.IsHeader ? null : model.SecondaryLabel, model.Secondary);
        }

        private static void SetButton(Button button, TMP_Text label, string text, Action action)
        {
            if (button == null) return;
            bool show = !string.IsNullOrEmpty(text) && action != null;
            button.gameObject.SetActive(show);
            if (show && label != null) label.text = text;
        }
    }
}
