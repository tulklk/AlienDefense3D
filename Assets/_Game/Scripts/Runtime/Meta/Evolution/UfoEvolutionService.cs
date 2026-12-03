using System;
using System.Collections.Generic;
using AlienDefense.Meta.Modifiers;
using AlienDefense.Progression;
using AlienDefense.Save;
using UnityEngine;

namespace AlienDefense.Meta.Evolution
{
    public enum UfoEvolutionState
    {
        /// <summary>The stage the UFO is right now.</summary>
        Current,

        /// <summary>Already passed on the way to the current stage (its bonuses still count).</summary>
        Owned,

        Available,

        /// <summary>The previous stage has not been reached yet.</summary>
        LockedPrevious,

        /// <summary>Player level too low.</summary>
        LockedLevel,

        /// <summary>A different branch was already chosen.</summary>
        BranchTaken,

        NotAffordable,
    }

    public readonly struct UfoEvolutionCheck
    {
        public readonly UfoEvolutionState State;
        public readonly string Reason;

        public UfoEvolutionCheck(UfoEvolutionState state, string reason)
        {
            State = state;
            Reason = reason;
        }
    }

    /// <summary>UFO evolution rules: the current stage (saved on the profile), what can be evolved next (previous
    /// stage, player level, exclusive branch, cost), the evolve transaction (meta items + coins all-or-nothing in one
    /// save) and the permanent bonuses of every stage reached (IMetaModifierSource -> MetaModifierService).</summary>
    public sealed class UfoEvolutionService : IMetaModifierSource
    {
        public const string CoinsId = "coins";

        private readonly PlayerProfileService _profile;
        private readonly UfoEvolutionCatalog _catalog;
        private readonly PlayerLevelCurve _levels;
        private readonly List<KeyValuePair<string, int>> _costBuffer = new List<KeyValuePair<string, int>>(5);

        public event Action ModifiersChanged;

        /// <summary>Raised after a successful evolve with the new stage.</summary>
        public event Action<UfoEvolutionData> Evolved;

        public UfoEvolutionService(PlayerProfileService profile, UfoEvolutionCatalog catalog, PlayerLevelCurve levels)
        {
            _profile = profile;
            _catalog = catalog;
            _levels = levels ?? new PlayerLevelCurve();
        }

        public UfoEvolutionCatalog Catalog => _catalog;

        /// <summary>The stage the UFO is now. Falls back to the catalog default (MK-I) for a new or repaired save.</summary>
        public UfoEvolutionData Current
        {
            get
            {
                UfoEvolutionData found = _catalog != null && _profile != null ? _catalog.Find(_profile.CurrentUfoEvolutionId) : null;
                return found != null ? found : _catalog != null ? _catalog.Default : null;
            }
        }

        public int PlayerLevel => _profile != null ? _levels.Evaluate(_profile.PlayerExperience).Level : 1;

        public bool IsOwned(UfoEvolutionData evolution)
        {
            if (evolution == null || _catalog == null)
            {
                return false;
            }

            return evolution == _catalog.Default || (_profile != null && _profile.IsUfoEvolutionUnlocked(evolution.Id));
        }

        /// <summary>The branch evolved so far, or Core when none yet.</summary>
        public UfoEvolutionBranch ChosenBranch
        {
            get
            {
                if (_catalog == null)
                {
                    return UfoEvolutionBranch.Core;
                }

                UfoEvolutionData[] list = _catalog.Evolutions;
                for (int i = 0; i < list.Length; i++)
                {
                    if (list[i] != null && list[i].IsBranch && IsOwned(list[i]))
                    {
                        return list[i].Branch;
                    }
                }

                return UfoEvolutionBranch.Core;
            }
        }

        /// <summary>Fills <paramref name="into"/> with (item id or "coins", amount). Cleared first.</summary>
        public void GetCosts(UfoEvolutionData evolution, List<KeyValuePair<string, int>> into)
        {
            into.Clear();
            if (evolution == null)
            {
                return;
            }

            EvolutionCost[] costs = evolution.Costs;
            for (int i = 0; i < costs.Length; i++)
            {
                if (!string.IsNullOrEmpty(costs[i].ItemId) && costs[i].Amount > 0)
                {
                    into.Add(new KeyValuePair<string, int>(costs[i].ItemId, costs[i].Amount));
                }
            }

            if (evolution.CoinCost > 0)
            {
                into.Add(new KeyValuePair<string, int>(CoinsId, evolution.CoinCost));
            }
        }

        public int GetOwned(string costId)
        {
            if (_profile == null)
            {
                return 0;
            }

            return costId == CoinsId ? _profile.MetaCurrency : _profile.GetItemAmount(costId);
        }

        public UfoEvolutionCheck Evaluate(UfoEvolutionData evolution)
        {
            if (evolution == null || _profile == null || _catalog == null)
            {
                return new UfoEvolutionCheck(UfoEvolutionState.LockedPrevious, "Unavailable");
            }

            if (evolution == Current)
            {
                return new UfoEvolutionCheck(UfoEvolutionState.Current, "CURRENT");
            }

            if (IsOwned(evolution))
            {
                return new UfoEvolutionCheck(UfoEvolutionState.Owned, "EVOLVED");
            }

            if (evolution.IsBranch)
            {
                UfoEvolutionBranch chosen = ChosenBranch;
                if (chosen != UfoEvolutionBranch.Core && chosen != evolution.Branch)
                {
                    return new UfoEvolutionCheck(UfoEvolutionState.BranchTaken, $"{chosen} path chosen");
                }
            }

            if (evolution.Previous != null && !IsOwned(evolution.Previous))
            {
                return new UfoEvolutionCheck(UfoEvolutionState.LockedPrevious, $"Needs {evolution.Previous.DisplayName}");
            }

            if (PlayerLevel < evolution.RequiredPlayerLevel)
            {
                return new UfoEvolutionCheck(UfoEvolutionState.LockedLevel, $"Player Lv {evolution.RequiredPlayerLevel}");
            }

            GetCosts(evolution, _costBuffer);
            for (int i = 0; i < _costBuffer.Count; i++)
            {
                if (GetOwned(_costBuffer[i].Key) < _costBuffer[i].Value)
                {
                    return new UfoEvolutionCheck(UfoEvolutionState.NotAffordable, "Not enough resources");
                }
            }

            return new UfoEvolutionCheck(UfoEvolutionState.Available, string.Empty);
        }

        /// <summary>Spends the cost (all or nothing, one save) and makes <paramref name="evolution"/> the current stage.</summary>
        public bool TryEvolve(UfoEvolutionData evolution)
        {
            if (Evaluate(evolution).State != UfoEvolutionState.Available)
            {
                return false;
            }

            GetCosts(evolution, _costBuffer);
            _profile.BeginBatch();
            try
            {
                for (int i = 0; i < _costBuffer.Count; i++)
                {
                    string id = _costBuffer[i].Key;
                    int amount = _costBuffer[i].Value;
                    bool spent = id == CoinsId ? _profile.TrySpendMetaCurrency(amount) : _profile.TrySpendItem(id, amount);
                    if (!spent)
                    {
                        Debug.LogError($"[UfoEvolutionService] Could not spend {amount} {id} for {evolution.Id}; evolve aborted.");
                        return false;
                    }
                }

                _profile.SetUfoEvolution(evolution.Id);
            }
            finally
            {
                _profile.EndBatch();
            }

            Evolved?.Invoke(evolution);
            ModifiersChanged?.Invoke();
            return true;
        }

        /// <summary>True when some stage can be evolved right now (red dot on the EVOLVE button).</summary>
        public bool HasAvailableEvolution()
        {
            if (_catalog == null)
            {
                return false;
            }

            UfoEvolutionData[] list = _catalog.Evolutions;
            for (int i = 0; i < list.Length; i++)
            {
                if (list[i] != null && Evaluate(list[i]).State == UfoEvolutionState.Available)
                {
                    return true;
                }
            }

            return false;
        }

        public void CollectModifiers(List<StatModifier> into)
        {
            if (_catalog == null)
            {
                return;
            }

            UfoEvolutionData[] list = _catalog.Evolutions;
            for (int i = 0; i < list.Length; i++)
            {
                UfoEvolutionData evolution = list[i];
                if (evolution == null || !IsOwned(evolution))
                {
                    continue;
                }

                StatModifier[] modifiers = evolution.Modifiers;
                for (int m = 0; m < modifiers.Length; m++)
                {
                    into.Add(modifiers[m]);
                }
            }
        }
    }
}
