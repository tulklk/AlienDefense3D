using System;
using System.Collections.Generic;
using UnityEngine;

namespace AlienDefense.UI.Localization
{
    /// <summary>Lightweight key -> English / Vietnamese text table (no Unity Localization package). Text lives in data,
    /// not in code; a missing key or language falls back to English, then to the caller's fallback string.</summary>
    [CreateAssetMenu(fileName = "LocalizationTable", menuName = "AlienDefense/UI/Localization Table")]
    public sealed class LocalizationTable : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            public string Key;
            [TextArea(1, 4)] public string En;
            [TextArea(1, 4)] public string Vi;
        }

        [SerializeField] private List<Entry> _entries = new List<Entry>();

        private Dictionary<string, Entry> _lookup;

        public int Count => _entries != null ? _entries.Count : 0;

        public bool TryGet(string key, string language, out string text)
        {
            text = null;
            if (string.IsNullOrEmpty(key) || _entries == null) return false;
            if (_lookup == null || _lookup.Count != _entries.Count) BuildLookup();
            if (!_lookup.TryGetValue(key, out Entry e) || e == null) return false;
            text = language == "vi" && !string.IsNullOrEmpty(e.Vi) ? e.Vi : e.En;
            return !string.IsNullOrEmpty(text);
        }

        private void BuildLookup()
        {
            _lookup = new Dictionary<string, Entry>(_entries.Count);
            for (int i = 0; i < _entries.Count; i++)
            {
                Entry e = _entries[i];
                if (e != null && !string.IsNullOrEmpty(e.Key)) _lookup[e.Key] = e;
            }
        }

#if UNITY_EDITOR
        public void EditorSet(List<Entry> entries)
        {
            _entries = entries ?? new List<Entry>();
            _lookup = null;
        }
#endif
    }

    /// <summary>Resolves localized strings for the player's chosen language (PlayerProfileService.LanguageCode). Plain
    /// object owned by ApplicationServices - not a singleton; views get it from their presenter.</summary>
    public sealed class TextLocalizer
    {
        private readonly LocalizationTable _table;
        private readonly Func<string> _languageSource;

        public TextLocalizer(LocalizationTable table, Func<string> languageSource)
        {
            _table = table;
            _languageSource = languageSource;
        }

        public string Language
        {
            get
            {
                string code = _languageSource != null ? _languageSource() : null;
                return code == "vi" ? "vi" : "en";
            }
        }

        public string Get(string key, string fallback)
        {
            return _table != null && _table.TryGet(key, Language, out string text) ? text : fallback;
        }

        /// <summary>Get + string.Format with the given arguments (falls back to the raw text on a bad format).</summary>
        public string Format(string key, string fallback, params object[] args)
        {
            string pattern = Get(key, fallback);
            try
            {
                return string.Format(pattern, args);
            }
            catch (FormatException)
            {
                return pattern;
            }
        }

        /// <summary>Applies every LocalizedLabel under <paramref name="root"/> (call once when a screen opens).</summary>
        public void Apply(Transform root)
        {
            if (root == null) return;
            LocalizedLabel[] labels = root.GetComponentsInChildren<LocalizedLabel>(true);
            for (int i = 0; i < labels.Length; i++)
            {
                labels[i].Apply(this);
            }
        }
    }
}
