using System;
using System.Collections.Generic;
using AlienDefense.Core;
using AlienDefense.Meta;
using AlienDefense.Progression;
using AlienDefense.Save;
using UnityEngine;

namespace AlienDefense.UI.MainMenu
{
    /// <summary>Completion Rewards list: every campaign level with chests (Level 2+, matching the main-menu carousel)
    /// and its Clear / 50%+ HP / Perfect chest states. All data is read from the shared ObjectiveRewardService and
    /// PlayerProfileService; claiming goes through MainMenuLevelSelectionPresenter.TryClaimObjective, the same path
    /// as the main-menu chests (one claim logic, one double-claim guard, one reward overlay).</summary>
    public sealed class CompletionRewardsPresenter : MonoBehaviour
    {
        [SerializeField]
        private CompletionRewardsPanelView _view;

        [SerializeField]
        private MetaItemCatalog _itemCatalog;

        [SerializeField]
        [Tooltip("Shown for rewards marked HideUntilUnlocked while their objective is not reached.")]
        private Sprite _mysteryIcon;

        [SerializeField]
        private Sprite _coinsIcon;

        [SerializeField]
        private Sprite _gemsIcon;

        [SerializeField, Min(1)]
        private int _maxRewardIcons = 3;

        private ApplicationServices _services;
        private MainMenuLevelSelectionPresenter _levelSelection;
        private readonly List<CompletionRewardIcon> _iconBuffer = new List<CompletionRewardIcon>(4);

        /// <summary>Raised after a refresh; true when at least one chest can be claimed (drives the rail badge).</summary>
        public event Action<bool> ClaimableChanged;

        public bool IsOpen => _view != null && _view.IsOpen;

        public void Initialize(ApplicationServices services, MainMenuLevelSelectionPresenter levelSelection)
        {
            _services = services;
            _levelSelection = levelSelection;
            if (_view != null)
            {
                _view.CloseClicked += Close;
                _view.ClaimClicked += HandleClaimClicked;
                _view.LevelClicked += HandleLevelClicked;
            }

            if (_levelSelection != null)
            {
                _levelSelection.ObjectiveClaimed += HandleObjectiveClaimedElsewhere;
            }

            ClaimableChanged?.Invoke(CountClaimable() > 0);
        }

        public void Open()
        {
            if (_view == null || _services?.LevelCatalog == null)
            {
                return;
            }

            int focusRow = Refresh();
            _view.Show();
            _view.ScrollToRow(focusRow);
        }

        public void Close()
        {
            _view?.Hide();
        }

        /// <summary>Back button support: closes the list when it is open.</summary>
        public bool TryHandleBack()
        {
            if (!IsOpen)
            {
                return false;
            }

            Close();
            return true;
        }

        public int CountClaimable()
        {
            ObjectiveRewardService rewards = _levelSelection != null ? _levelSelection.RewardService : null;
            LevelCatalog catalog = _services?.LevelCatalog;
            if (rewards == null || catalog == null)
            {
                return 0;
            }

            int count = 0;
            for (int i = 1; i < catalog.Count; i++)
            {
                LevelCatalogEntry entry = catalog.GetEntry(i);
                if (entry?.LevelId == null) continue;
                for (int k = 0; k < 3; k++)
                {
                    if (rewards.GetUiState(entry.LevelId, CompletionRewardRowView.KindAt(k)) == ObjectiveRewardUiState.Claimable)
                    {
                        count++;
                    }
                }
            }

            return count;
        }

        /// <summary>Rebinds every row. Returns the row to focus: the first claimable chest, else the highest unlocked level.</summary>
        private int Refresh()
        {
            LevelCatalog catalog = _services.LevelCatalog;
            ObjectiveRewardService rewards = _levelSelection != null ? _levelSelection.RewardService : null;
            ILevelAccessProvider access = _levelSelection != null ? _levelSelection.AccessProvider : null;
            int rowCount = Mathf.Max(0, catalog.Count - 1);
            _view.SetRowCount(rowCount);

            string highestUnlocked = _services.PlayerProfileService?.HighestUnlockedLevelId;
            int currentIndex = catalog.IndexOf(highestUnlocked);
            int firstClaimableRow = -1;
            int claimed = 0;
            int claimable = 0;
            int total = 0;

            for (int i = 1; i < catalog.Count; i++)
            {
                int row = i - 1;
                CompletionRewardRowView view = _view.GetRow(row);
                LevelCatalogEntry entry = catalog.GetEntry(i);
                if (view == null || entry?.LevelId == null)
                {
                    continue;
                }

                bool unlocked = access == null || access.IsUnlocked(entry.LevelId);
                LevelProgressSnapshot progress = _services.PlayerProfileService != null
                    ? _services.PlayerProfileService.GetLevelProgress(entry.LevelId)
                    : LevelProgressSnapshot.NotStarted(entry.LevelId);

                string status = unlocked
                    ? LevelStatusFormatter.Format(progress, entry.LevelDefinition != null ? entry.LevelDefinition.BaseMaxHealth : 0)
                    : LevelStatusFormatter.FormatLockedRequirement(LevelTitleFormatter.Format(i));
                Sprite preview = unlocked ? entry.MenuPreviewSprite : entry.MenuPreviewSpriteLocked;
                view.SetLevel(i, LevelTitleFormatter.Format(i + 1), status, preview, unlocked, i == currentIndex);

                for (int k = 0; k < 3; k++)
                {
                    LevelObjectiveKind kind = CompletionRewardRowView.KindAt(k);
                    ObjectiveRewardUiState ui = rewards != null ? rewards.GetUiState(entry.LevelId, kind) : ObjectiveRewardUiState.Locked;
                    CompletionChestState state = !unlocked ? CompletionChestState.LevelLocked
                        : ui == ObjectiveRewardUiState.Claimable ? CompletionChestState.Claimable
                        : ui == ObjectiveRewardUiState.Claimed ? CompletionChestState.Claimed
                        : CompletionChestState.NotAchieved;

                    total++;
                    if (state == CompletionChestState.Claimed) claimed++;
                    if (state == CompletionChestState.Claimable)
                    {
                        claimable++;
                        if (firstClaimableRow < 0) firstClaimableRow = row;
                    }

                    FillIcons(rewards, entry.LevelId, kind, ui);
                    view.SetChest(k, state, _iconBuffer);
                }
            }

            _view.SetSummary(claimable > 0
                ? $"Chests claimed {claimed}/{total}  ·  <color=#7CFF6B>{claimable} ready to claim</color>"
                : $"Chests claimed {claimed}/{total}");
            ClaimableChanged?.Invoke(claimable > 0);

            if (firstClaimableRow >= 0) return firstClaimableRow;
            return Mathf.Clamp(currentIndex - 1, 0, Mathf.Max(0, rowCount - 1));
        }

        private void FillIcons(ObjectiveRewardService rewards, string levelId, LevelObjectiveKind kind, ObjectiveRewardUiState ui)
        {
            _iconBuffer.Clear();
            if (rewards == null)
            {
                return;
            }

            IReadOnlyList<ObjectiveRewardEntry> entries = rewards.GetRewardEntries(levelId, kind);
            for (int i = 0; i < entries.Count && _iconBuffer.Count < _maxRewardIcons; i++)
            {
                ObjectiveRewardEntry e = entries[i];
                if (e == null || e.Amount <= 0)
                {
                    continue;
                }

                // Same rule as the main-menu reward bubble: hidden rewards stay a mystery until the objective is reached.
                bool mystery = e.HideUntilUnlocked && ui == ObjectiveRewardUiState.Locked;
                Sprite icon = mystery ? _mysteryIcon : ResolveIcon(e);
                _iconBuffer.Add(new CompletionRewardIcon(icon, e.Amount));
            }
        }

        private Sprite ResolveIcon(ObjectiveRewardEntry e)
        {
            if (e.Kind == ObjectiveRewardKind.Coins) return _coinsIcon;
            if (e.Kind == ObjectiveRewardKind.Gems) return _gemsIcon;
            return _itemCatalog != null && _itemCatalog.TryGet(e.ItemId, out MetaItemDefinition def) && def != null ? def.Icon : null;
        }

        private void HandleClaimClicked(int catalogIndex, LevelObjectiveKind kind)
        {
            if (_levelSelection == null)
            {
                return;
            }

            // The selection presenter raises ObjectiveClaimed on success, which refreshes this list.
            _levelSelection.TryClaimObjective(catalogIndex, kind);
        }

        private void HandleLevelClicked(int catalogIndex)
        {
            _levelSelection?.SelectLevel(catalogIndex);
            Close();
        }

        private void HandleObjectiveClaimedElsewhere()
        {
            if (IsOpen)
            {
                Refresh();
            }
            else
            {
                ClaimableChanged?.Invoke(CountClaimable() > 0);
            }
        }

        private void OnDestroy()
        {
            if (_view != null)
            {
                _view.CloseClicked -= Close;
                _view.ClaimClicked -= HandleClaimClicked;
                _view.LevelClicked -= HandleLevelClicked;
            }

            if (_levelSelection != null)
            {
                _levelSelection.ObjectiveClaimed -= HandleObjectiveClaimedElsewhere;
            }
        }
    }
}
