using System;
using System.Collections.Generic;
using UnityEngine;

namespace AlienDefense.Meta.Saucers
{
    /// <summary>The Galactic Saucer Collection (MetaContentCatalog.Saucers). The default saucer (the original UFO,
    /// saucer_001) is always owned.</summary>
    [CreateAssetMenu(fileName = "SaucerCatalog", menuName = "AlienDefense/Meta/Saucer Catalog")]
    public sealed class SaucerCatalog : ScriptableObject
    {
        public const string DefaultId = "saucer_001";

        [SerializeField] private SaucerDefinition[] _saucers = Array.Empty<SaucerDefinition>();
        [SerializeField, Tooltip("Saucer Card costs (unlock + stars) and the approval gates.")]
        private SaucerProgressionConfig _progression;

        public SaucerProgressionConfig Progression => _progression;

        public IReadOnlyList<SaucerDefinition> Saucers => _saucers ?? Array.Empty<SaucerDefinition>();
        public int Count => Saucers.Count;

        public SaucerDefinition Default
        {
            get
            {
                SaucerDefinition byId = Get(DefaultId);
                if (byId != null) return byId;
                foreach (SaucerDefinition s in Saucers) if (s != null && s.IsDefault) return s;
                return Saucers.Count > 0 ? Saucers[0] : null;
            }
        }

        public SaucerDefinition Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (SaucerDefinition s in Saucers)
            {
                if (s != null && s.Id == id) return s;
            }

            return null;
        }

#if UNITY_EDITOR
        public void EditorSetup(SaucerDefinition[] saucers) => _saucers = saucers;
        public void EditorSetProgression(SaucerProgressionConfig progression) => _progression = progression;
#endif
    }
}
