using TMPro;
using UnityEngine;

namespace AlienDefense.UI.Localization
{
    /// <summary>Marks a static TMP label with a localization key; the owning presenter applies the text through
    /// TextLocalizer.Apply when the screen opens (no lookups per frame, no global access). The text the builder wrote
    /// is the English fallback.</summary>
    [RequireComponent(typeof(TMP_Text))]
    public sealed class LocalizedLabel : MonoBehaviour
    {
        [SerializeField] private string _key;
        [SerializeField] private string _fallback;

        private TMP_Text _text;

        public string Key => _key;

        public void Configure(string key, string fallback)
        {
            _key = key;
            _fallback = fallback;
        }

        public void Apply(TextLocalizer localizer)
        {
            if (_text == null) _text = GetComponent<TMP_Text>();
            if (_text == null || localizer == null || string.IsNullOrEmpty(_key)) return;
            _text.text = localizer.Get(_key, string.IsNullOrEmpty(_fallback) ? _text.text : _fallback);
        }
    }
}
