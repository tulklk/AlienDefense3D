using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Profile
{
    /// <summary>One "[icon] Label ........ value" line of the profile card (prefab Prefabs/UI/Profile/ProfileStatRow).
    /// Icon and label are authored per instance; the presenter only pushes the value.</summary>
    public sealed class ProfileStatRowView : MonoBehaviour
    {
        [SerializeField]
        private Image _icon;

        [SerializeField]
        private TMP_Text _labelText;

        [SerializeField]
        private TMP_Text _valueText;

        [SerializeField]
        [Tooltip("Divider under the row (hidden on the last row).")]
        private GameObject _separator;

        public void Wire(Image icon, TMP_Text labelText, TMP_Text valueText, GameObject separator = null)
        {
            _icon = icon;
            _labelText = labelText;
            _valueText = valueText;
            _separator = separator;
        }

        public void SetContent(Sprite icon, string label, bool showSeparator)
        {
            if (_icon != null)
            {
                _icon.sprite = icon;
                _icon.enabled = icon != null;
            }

            if (_labelText != null)
            {
                _labelText.text = label ?? string.Empty;
            }

            if (_separator != null)
            {
                _separator.SetActive(showSeparator);
            }
        }

        /// <summary>Empty / missing values show "0" - never null, NaN or -1.</summary>
        public void SetValue(string value)
        {
            if (_valueText != null)
            {
                _valueText.text = string.IsNullOrEmpty(value) ? "0" : value;
            }
        }
    }
}
