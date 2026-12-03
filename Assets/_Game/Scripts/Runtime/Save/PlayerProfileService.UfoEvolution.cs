namespace AlienDefense.Save
{
    /// <summary>UFO evolution state (meta roadmap phase 3). The only place the save's evolution record is read or
    /// changed; UfoEvolutionService owns the rules (path, costs, requirements).</summary>
    public sealed partial class PlayerProfileService
    {
        private UfoEvolutionSaveData UfoEvolution
        {
            get
            {
                if (_data.UfoEvolution == null)
                {
                    _data.UfoEvolution = new UfoEvolutionSaveData();
                }

                _data.UfoEvolution.Unlocked ??= new System.Collections.Generic.List<string>();
                return _data.UfoEvolution;
            }
        }

        /// <summary>Empty when the UFO is still the starting evolution.</summary>
        public string CurrentUfoEvolutionId => UfoEvolution.CurrentId ?? string.Empty;

        public bool IsUfoEvolutionUnlocked(string evolutionId)
        {
            return !string.IsNullOrEmpty(evolutionId) && UfoEvolution.Unlocked.Contains(evolutionId);
        }

        /// <summary>Makes <paramref name="evolutionId"/> the current evolution and records it as reached. Saves
        /// (inside the caller's batch if one is open).</summary>
        public void SetUfoEvolution(string evolutionId)
        {
            if (string.IsNullOrWhiteSpace(evolutionId))
            {
                return;
            }

            UfoEvolutionSaveData record = UfoEvolution;
            if (!record.Unlocked.Contains(evolutionId))
            {
                record.Unlocked.Add(evolutionId);
            }

            record.CurrentId = evolutionId;
            RequestImmediateSave();
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>Debug menu only: back to the starting UFO. Spent materials are not refunded.</summary>
        public void DebugResetUfoEvolution()
        {
            UfoEvolutionSaveData record = UfoEvolution;
            record.CurrentId = string.Empty;
            record.Unlocked.Clear();
            RequestImmediateSave();
        }
#endif
    }
}
