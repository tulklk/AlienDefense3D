using System.Collections.Generic;
using AlienDefense.Core;
using AlienDefense.Meta;
using AlienDefense.Progression;
using AlienDefense.Save;
using UnityEngine;

namespace AlienDefense.UI.MainMenu
{
    /// <summary>Drives center level-selection + Play. Level 1 hides objectives; Level 2+ shows claimable chests.</summary>
    public sealed class MainMenuLevelSelectionPresenter : MonoBehaviour
    {
        [SerializeField]
        private MainMenuLevelSelectionView _view;

        [SerializeField]
        private LevelPreviewView _previewView;

        [SerializeField]
        private PlayButtonView _playButtonView;

        [SerializeField]
        private ObjectiveRewardOverlayView _rewardOverlay;

        [SerializeField]
        [Tooltip("Chest opening reward reveal (menu \"Build Chest Reward Popup\"). When empty the old overlay is used.")]
        private AlienDefense.UI.Rewards.ChestRewardPopupView _chestRewardPopup;

        [SerializeField]
        private MetaItemCatalog _metaItemCatalog;

        private ApplicationServices _services;
        private ILevelAccessProvider _accessProvider;
        private ObjectiveRewardService _rewardService;
        private int _selectedIndex;
        private int _navigationDirection;
        private Coroutine _revealRoutine;
        private LevelObjectivePresentation[] _shownObjectives;

        private void OnDisable()
        {
            // Disabled while the reveal was still waiting for the transition: the coroutine is gone, so drop the
            // armed "before" look and show the saved state.
            if (_revealRoutine != null)
            {
                _revealRoutine = null;
                _view?.SetObjectives(_shownObjectives);
            }
        }

        public void Initialize(ApplicationServices services)
        {
            _services = services;
            _accessProvider = services.PlayerProfileService != null
                ? new ProfileLevelAccessProvider(services.PlayerProfileService, services.LevelCatalog)
                : new DefaultLevelAccessProvider(services.LevelCatalog);

            if (services.PlayerProfileService != null && services.LevelCatalog != null)
            {
                _rewardService = new ObjectiveRewardService(services.PlayerProfileService, services.LevelCatalog);
            }

            if (_chestRewardPopup != null)
            {
                _chestRewardPopup.Configure(_metaItemCatalog, null, null, services.SettingsService);
            }

            if (_view != null)
            {
                _view.PreviousClicked += HandlePreviousClicked;
                _view.NextClicked += HandleNextClicked;
                _view.MoreClicked += HandleMoreClicked;
                _view.ObjectiveClaimClicked += HandleObjectiveClaimClicked;
            }

            if (_playButtonView != null)
            {
                _playButtonView.Clicked += HandlePlayClicked;
            }

            _selectedIndex = ResolveInitialIndex();
            RefreshCurrentLevel();
        }

        private int ResolveInitialIndex()
        {
            LevelCatalog catalog = _services.LevelCatalog;
            if (catalog == null || catalog.Count == 0)
            {
                return 0;
            }

            // Just won a level that newly achieved objective chests: open on that level so their reveal is seen.
            // (Index 0 shows no chests, so it never takes over the selection.)
            PendingObjectiveReveal reveal = _services.PendingObjectiveReveal;
            if (reveal != null && reveal.HasPending)
            {
                int revealIndex = catalog.IndexOf(reveal.LevelId);
                if (revealIndex > 0)
                {
                    return revealIndex;
                }

                reveal.Clear(); // nothing to show it on
            }

            string highestUnlocked = _services.PlayerProfileService?.HighestUnlockedLevelId;
            int index = catalog.IndexOf(highestUnlocked);
            return index >= 0 ? index : 0;
        }

        /// <summary>The reveal waits for the scene transition to finish, so it is not played behind the fade.</summary>
        private System.Collections.IEnumerator PlayObjectiveRevealWhenVisible()
        {
            while (_services?.SceneTransition != null && _services.SceneTransition.IsTransitioning)
            {
                yield return null;
            }

            _revealRoutine = null;
            _view?.PlayPreparedObjectiveReveal();
        }

        private void HandlePreviousClicked()
        {
            if (_selectedIndex <= 0)
            {
                return;
            }

            _selectedIndex--;
            _navigationDirection = -1;
            RefreshCurrentLevel();
        }

        private void HandleNextClicked()
        {
            LevelCatalog catalog = _services?.LevelCatalog;
            if (catalog == null || _selectedIndex >= catalog.Count - 1)
            {
                return;
            }

            _selectedIndex++;
            _navigationDirection = 1;
            RefreshCurrentLevel();
        }

        private void HandleMoreClicked()
        {
            Debug.Log("[MainMenuLevelSelectionPresenter] More requested (no MainMenuMorePanel yet).");
        }

        private void HandlePlayClicked()
        {
            if (_services == null || _services.SceneTransition == null || _services.SceneTransition.IsTransitioning)
            {
                return;
            }

            LevelCatalog catalog = _services.LevelCatalog;
            if (catalog == null || _selectedIndex < 0 || _selectedIndex >= catalog.Count)
            {
                return;
            }

            LevelCatalogEntry entry = catalog.GetEntry(_selectedIndex);
            if (entry == null || !_accessProvider.IsUnlocked(entry.LevelId))
            {
                return;
            }

            if (_services.Wallet != null && _services.Wallet.IsAuthoritative && _services.Wallet.Status == AlienDefense.Economy.WalletSyncStatus.Loading)
            {
                _playButtonView?.PlayDenied(); // a server-wallet account still syncing: never fall back to the device energy
                return;
            }

            if (_services.PlayEnergy != null && _services.PlayEnergy.IsServerAuthoritative && _services.Wallet != null)
            {
                StartOnServer(entry); // Mail 7.0: server Play Energy - the server debits the entry, the level loads after its answer
                return;
            }

            // Starting a level costs lobby energy; without enough, the button shakes and nothing loads.
            if (_services.PlayEnergy != null && !_services.PlayEnergy.TrySpendForLevel(System.DateTime.UtcNow))
            {
                _playButtonView?.PlayDenied();
                return;
            }

            _services.LiveOps?.Launch.Clear(); // a campaign battle never picks up a mode ticket
            _services.LevelLaunchContext.SetSelectedLevel(entry.LevelId);
            _services.SceneTransition.TryLoadSceneViaBootstrap(entry.SceneName);
        }

        private bool _serverStartBusy;

        /// <summary>Server entry debit (same id retried after a lost answer: charged once), then the usual load.</summary>
        private async void StartOnServer(LevelCatalogEntry entry)
        {
            if (_serverStartBusy) return; // double tap: one request in flight
            _serverStartBusy = true;
            try
            {
                AlienDefense.Economy.WalletSpendResult r = await _services.Wallet.SpendEnergyAsync("campaign_entry");
                if (this == null || _services == null || _services.SceneTransition == null || _services.SceneTransition.IsTransitioning) return;
                if (r != AlienDefense.Economy.WalletSpendResult.Applied && r != AlienDefense.Economy.WalletSpendResult.AlreadyApplied)
                {
                    _playButtonView?.PlayDenied(); // not enough energy / offline (the same id is retried on the next tap)
                    return;
                }

                _services.LiveOps?.Launch.Clear();
                _services.LevelLaunchContext.SetSelectedLevel(entry.LevelId);
                _services.SceneTransition.TryLoadSceneViaBootstrap(entry.SceneName);
            }
            finally
            {
                _serverStartBusy = false;
            }
        }

        private void HandleObjectiveClaimClicked(LevelObjectiveKind kind)
        {
            TryClaimObjective(_selectedIndex, kind);
        }

        /// <summary>Shared objective-chest data for other menu screens (Completion Rewards list).</summary>
        public ObjectiveRewardService RewardService => _rewardService;

        public ILevelAccessProvider AccessProvider => _accessProvider;

        public int SelectedIndex => _selectedIndex;

        /// <summary>Android back while the chest reward reveal is open: skip / collect it.</summary>
        public bool TryHandleBack() => _chestRewardPopup != null && _chestRewardPopup.TryHandleBack();

        public event System.Action ObjectiveClaimed;

        /// <summary>Claims one objective chest of any catalog level through the same path as the main-menu chests
        /// (ObjectiveRewardService.TryClaim: eligibility + double-claim guard + save), then shows the reward overlay.</summary>
        public bool TryClaimObjective(int catalogIndex, LevelObjectiveKind kind)
        {
            if (_rewardService == null || _services?.LevelCatalog == null || catalogIndex <= 0 || catalogIndex >= _services.LevelCatalog.Count)
            {
                return false;
            }

            LevelCatalogEntry entry = _services.LevelCatalog.GetEntry(catalogIndex);
            if (entry == null || !_rewardService.TryClaim(entry.LevelId, kind, out List<GrantedObjectiveReward> granted))
            {
                return false;
            }

            // The rewards are granted and saved at this point; the popup only shows what was granted.
            if (granted != null && granted.Count > 0)
            {
                if (_chestRewardPopup != null)
                {
                    _chestRewardPopup.ShowObjectiveRewards(granted, kind);
                }
                else if (_rewardOverlay != null)
                {
                    _rewardOverlay.Show(granted);
                }
            }

            RefreshCurrentLevel();
            ObjectiveClaimed?.Invoke();
            return true;
        }

        /// <summary>Shows a catalog level in the main-menu carousel (Completion Rewards "go" arrow).</summary>
        public void SelectLevel(int catalogIndex)
        {
            if (_services?.LevelCatalog == null || catalogIndex < 0 || catalogIndex >= _services.LevelCatalog.Count) return;
            _navigationDirection = catalogIndex > _selectedIndex ? 1 : -1;
            _selectedIndex = catalogIndex;
            RefreshCurrentLevel();
        }

        private void RefreshCurrentLevel()
        {
            LevelCatalog catalog = _services?.LevelCatalog;
            if (catalog == null || catalog.Count == 0 || _view == null)
            {
                return;
            }

            LevelCatalogEntry entry = catalog.GetEntry(_selectedIndex);
            if (entry == null || entry.LevelDefinition == null)
            {
                return;
            }

            bool isUnlocked = _accessProvider.IsUnlocked(entry.LevelId);
            LevelProgressSnapshot progress = _services.PlayerProfileService != null
                ? _services.PlayerProfileService.GetLevelProgress(entry.LevelId)
                : LevelProgressSnapshot.NotStarted(entry.LevelId);

            string title = LevelTitleFormatter.Format(_selectedIndex + 1);
            string status = isUnlocked
                ? LevelStatusFormatter.Format(progress, entry.LevelDefinition.BaseMaxHealth)
                : LevelStatusFormatter.FormatLockedRequirement(_selectedIndex > 0 ? LevelTitleFormatter.Format(_selectedIndex) : null);

            _view.SetTitle(title);
            _view.SetStatus(status);
            _view.SetNavigationAvailable(_selectedIndex > 0, _selectedIndex < catalog.Count - 1);
            // Level 1 (index 0): hide objectives; Level 2+ shows claimable chests + preview bubble.
            LevelObjectivePresentation[] objectives =
                _selectedIndex == 0 ? null : BuildObjectives(entry.LevelId, progress, isUnlocked);

            if (_revealRoutine != null)
            {
                StopCoroutine(_revealRoutine);
                _revealRoutine = null;
            }

            // Only right after a win, only for the level that was won, only once: the note is consumed here, so any
            // later refresh (navigation, claim, menu reload) shows the saved state with no animation.
            _shownObjectives = objectives;
            if (objectives != null && _services.PendingObjectiveReveal != null &&
                _services.PendingObjectiveReveal.TryConsume(entry.LevelId, out int previouslyAchieved, out _) &&
                isActiveAndEnabled)
            {
                _view.PrepareObjectiveReveal(objectives, previouslyAchieved);
                _revealRoutine = StartCoroutine(PlayObjectiveRevealWhenVisible());
            }
            else
            {
                _view.SetObjectives(objectives);
            }

            Sprite previewSprite = isUnlocked ? entry.MenuPreviewSprite : entry.MenuPreviewSpriteLocked;
            _previewView?.ShowPreview(previewSprite, isUnlocked, _navigationDirection);
            _navigationDirection = 0;

            bool canPlay = isUnlocked;
            _playButtonView?.SetVisible(canPlay);
            _playButtonView?.SetPlayedBefore(progress.IsCompleted);
            _playButtonView?.ShowEnergyCost(_services?.PlayEnergy != null ? _services.PlayEnergy.CostPerLevel : 0);
            _playButtonView?.SetInteractable(canPlay);
        }

        /// <summary>Maps BestStars thresholds onto Clear / HP50 / Perfect claim states. Level 1 skipped at call site.</summary>
        private LevelObjectivePresentation[] BuildObjectives(string levelId, LevelProgressSnapshot progress, bool isUnlocked)
        {
            return new[]
            {
                BuildOne(levelId, LevelObjectiveKind.Clear, "Clear", progress, isUnlocked),
                BuildOne(levelId, LevelObjectiveKind.Hp50, "50%+ HP", progress, isUnlocked),
                BuildOne(levelId, LevelObjectiveKind.Perfect, "Perfect", progress, isUnlocked),
            };
        }

        private LevelObjectivePresentation BuildOne(
            string levelId,
            LevelObjectiveKind kind,
            string label,
            LevelProgressSnapshot progress,
            bool isUnlocked)
        {
            ObjectiveRewardUiState rewardState = ObjectiveRewardUiState.Locked;
            if (_rewardService != null)
            {
                rewardState = _rewardService.GetUiState(levelId, kind);
            }
            else if (isUnlocked)
            {
                bool achieved = ObjectiveRewardService.IsObjectiveAchieved(progress, kind);
                rewardState = achieved
                    ? (progress.IsObjectiveRewardClaimed(kind) ? ObjectiveRewardUiState.Claimed : ObjectiveRewardUiState.Claimable)
                    : ObjectiveRewardUiState.Locked;
            }

            LevelObjectiveState legacy = rewardState == ObjectiveRewardUiState.Locked
                ? (isUnlocked ? LevelObjectiveState.Incomplete : LevelObjectiveState.Locked)
                : LevelObjectiveState.Completed;

            ObjectiveRewardPreviewEntry[] preview = BuildPreview(levelId, kind, rewardState);
            return new LevelObjectivePresentation(kind, label, legacy, rewardState, preview);
        }

        private ObjectiveRewardPreviewEntry[] BuildPreview(string levelId, LevelObjectiveKind kind, ObjectiveRewardUiState state)
        {
            if (_rewardService == null)
            {
                return System.Array.Empty<ObjectiveRewardPreviewEntry>();
            }

            IReadOnlyList<ObjectiveRewardEntry> entries = _rewardService.GetRewardEntries(levelId, kind);
            var list = new List<ObjectiveRewardPreviewEntry>(entries.Count);
            for (int i = 0; i < entries.Count; i++)
            {
                ObjectiveRewardEntry e = entries[i];
                if (e == null || e.Amount <= 0)
                {
                    continue;
                }

                bool mystery = e.HideUntilUnlocked && state == ObjectiveRewardUiState.Locked;
                list.Add(new ObjectiveRewardPreviewEntry(e.ItemId, e.Amount, mystery));
            }

            return list.ToArray();
        }

        private void OnDestroy()
        {
            if (_view != null)
            {
                _view.PreviousClicked -= HandlePreviousClicked;
                _view.NextClicked -= HandleNextClicked;
                _view.MoreClicked -= HandleMoreClicked;
                _view.ObjectiveClaimClicked -= HandleObjectiveClaimClicked;
            }

            if (_playButtonView != null)
            {
                _playButtonView.Clicked -= HandlePlayClicked;
            }
        }
    }
}
