using System;
using UnityEngine;

namespace AlienDefense.Meta.Evolution
{
    /// <summary>Every UFO evolution stage (MK-I -> MK-II -> MK-III -> Hunter / Collector / Warship). Assigned on
    /// MetaContentCatalog.</summary>
    [CreateAssetMenu(fileName = "UfoEvolutionCatalog", menuName = "AlienDefense/Meta/UFO Evolution Catalog")]
    public sealed class UfoEvolutionCatalog : ScriptableObject
    {
        [SerializeField]
        private UfoEvolutionData[] _evolutions = Array.Empty<UfoEvolutionData>();

        [SerializeField]
        [Tooltip("The stage every UFO starts as (MK-I). Free and always owned.")]
        private UfoEvolutionData _default;

        public UfoEvolutionData[] Evolutions => _evolutions ?? Array.Empty<UfoEvolutionData>();
        public UfoEvolutionData Default => _default;

        public UfoEvolutionData Find(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return null;
            }

            UfoEvolutionData[] list = Evolutions;
            for (int i = 0; i < list.Length; i++)
            {
                if (list[i] != null && list[i].Id == id)
                {
                    return list[i];
                }
            }

            return null;
        }

#if UNITY_EDITOR
        public void EditorSetup(UfoEvolutionData[] evolutions, UfoEvolutionData defaultEvolution)
        {
            _evolutions = evolutions;
            _default = defaultEvolution;
        }
#endif
    }
}
