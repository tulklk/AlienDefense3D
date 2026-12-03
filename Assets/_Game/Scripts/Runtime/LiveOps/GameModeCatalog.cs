using System;
using System.Collections.Generic;
using UnityEngine;

namespace AlienDefense.LiveOps
{
    /// <summary>Every game mode this build can play, plus the shared mode HUD / result prefabs instantiated into a level when a
    /// mode battle runs (so the five campaign level scenes need no per-mode UI). Config only; no runtime state.</summary>
    [CreateAssetMenu(fileName = "GameModeCatalog", menuName = "AlienDefense/LiveOps/Game Mode Catalog")]
    public sealed class GameModeCatalog : ScriptableObject
    {
        [SerializeField] private GameModeDefinition[] _modes = Array.Empty<GameModeDefinition>();
        [SerializeField, Tooltip("Mode HUD (wave / score / timer / boss phase / objectives), instantiated into mode battles.")]
        private GameObject _battleHudPrefab;
        [SerializeField, Tooltip("Mode result screen, instantiated when a mode battle ends.")]
        private GameObject _resultPanelPrefab;
        [SerializeField, Tooltip("Battle onboarding hint (first campaign level), instantiated only while battle steps are due.")]
        private GameObject _battleHintPrefab;

        public IReadOnlyList<GameModeDefinition> Modes => _modes ?? Array.Empty<GameModeDefinition>();
        public GameObject BattleHudPrefab => _battleHudPrefab;
        public GameObject ResultPanelPrefab => _resultPanelPrefab;
        public GameObject BattleHintPrefab => _battleHintPrefab;

        public bool TryGet(string modeId, out GameModeDefinition mode)
        {
            if (_modes != null && !string.IsNullOrEmpty(modeId))
            {
                foreach (GameModeDefinition m in _modes)
                {
                    if (m != null && m.ModeId == modeId)
                    {
                        mode = m;
                        return true;
                    }
                }
            }

            mode = null;
            return false;
        }

        /// <summary>Every configuration problem (duplicate ids, missing maps, invalid templates). Empty = valid.</summary>
        public List<string> Validate(Func<string, bool> levelExists)
        {
            var problems = new List<string>();
            var seen = new HashSet<string>();
            if (_modes == null) return problems;
            foreach (GameModeDefinition m in _modes)
            {
                if (m == null)
                {
                    problems.Add(name + ": null mode entry");
                    continue;
                }

                if (!seen.Add(m.ModeId)) problems.Add("duplicate mode id " + m.ModeId);
                string error = m.Validate(levelExists);
                if (error.Length > 0) problems.Add(error);
            }

            return problems;
        }
    }
}
