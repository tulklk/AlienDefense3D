using System.Collections.Generic;
using AlienDefense.Building;
using AlienDefense.Core;
using AlienDefense.Save;
using AlienDefense.Towers;
using AlienDefense.UI.MainMenu;
using UnityEngine;

namespace AlienDefense.UI
{
    /// <summary>Shows the "Choose Tower" popup (see PlayerBuildNodeProximityController - opened once a node is charged
    /// to the cheapest tower's price) offering 3 random towers from the level's catalog (TowerChoiceDealer); picking an
    /// affordable card builds it via EnergyTowerTransactionService. Pauses GameSpeed (not GameFlow - a mid-gameplay
    /// choice, not the manual Pause menu) while a choice is pending.
    ///
    /// Energy is explicit: the panel shows what the player can spend (node charge + carried Energy) and every card
    /// its price and state (READY / Need N / Capacity / Locked). Tapping a card that cannot be built explains what is
    /// missing instead of doing nothing; Continue closes the panel and the node keeps its Energy, so the player can
    /// save up for a stronger tower. All prices come from TowerDefinition (level 1 Energy Cost).</summary>
    public sealed class TowerChoicePresenter : MonoBehaviour
    {
        private const string AdvancedTowerTip = "advanced_tower_energy";

        [SerializeField]
        private TowerChoiceView _view;

        private EnergyTowerTransactionService _transactionService;
        private TowerDefinition[] _catalog;
        private GameSpeedController _gameSpeed;
        private PlayerProfileService _profile;
        private TowerMetaUpgradeService _metaUpgrades;
        private BuildNode _pendingNode;

        private readonly TowerChoiceDealer _dealer = new TowerChoiceDealer();
        private readonly List<TowerDefinition> _hand = new List<TowerDefinition>(3);
        private TowerChoiceCardData[] _cards = System.Array.Empty<TowerChoiceCardData>();
        private bool _choosing;
        private bool _tipShownThisRun;
        private System.Predicate<TowerDefinition> _canAfford;

        public bool IsShowing => _pendingNode != null;

        /// <summary>Whether at least one catalog tower is currently affordable - gates whether opening this
        /// popup is even worth it (see PlayerBuildNodeProximityController.ResolveChannelComplete).</summary>
        public bool HasAnyAffordableTower()
        {
            return HasAnyAffordableTower(null);
        }

        /// <summary>Same, counting the Energy already deposited into <paramref name="node"/> (see
        /// EnergyTowerTransactionService.TryDeposit).</summary>
        public bool HasAnyAffordableTower(BuildNode node)
        {
            if (_catalog == null || _transactionService == null)
            {
                return false;
            }

            for (int i = 0; i < _catalog.Length; i++)
            {
                if (_catalog[i] != null && _transactionService.CanAffordBuild(node, _catalog[i]))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The cheapest build price in the catalog: an empty node's minimum charge (Choose Tower opens there).</summary>
        public int CheapestBuildCost()
        {
            return BuildCostExtreme(true);
        }

        /// <summary>The highest build price in the catalog: how much an empty node can store, so a player can save up
        /// for any tower on offer. Read from the data - adding a pricier tower raises it.</summary>
        public int MostExpensiveBuildCost()
        {
            return BuildCostExtreme(false);
        }

        private int BuildCostExtreme(bool cheapest)
        {
            if (_catalog == null || _transactionService == null)
            {
                return 0;
            }

            int best = cheapest ? int.MaxValue : 0;
            for (int i = 0; i < _catalog.Length; i++)
            {
                if (_catalog[i] == null)
                {
                    continue;
                }

                int cost = _transactionService.GetBuildCost(_catalog[i]);
                if (cost <= 0)
                {
                    continue; // missing config: never treated as a free tower (see CostOf)
                }

                best = cheapest ? Mathf.Min(best, cost) : Mathf.Max(best, cost);
            }

            return best == int.MaxValue ? 0 : best;
        }

        /// <param name="profile">Optional - Gem total on the panel and the one-time hint flag.</param>
        /// <param name="metaUpgrades">Optional - each card shows the tower's permanent (Defense tab) level from it. That level
        /// only raises damage; the tower is still built at its lowest in-level level.</param>
        public void Initialize(EnergyTowerTransactionService transactionService, TowerDefinition[] catalog,
            GameSpeedController gameSpeed, PlayerProfileService profile = null, TowerMetaUpgradeService metaUpgrades = null)
        {
            Unsubscribe();

            _transactionService = transactionService;
            _catalog = catalog;
            _gameSpeed = gameSpeed;
            _profile = profile;
            _metaUpgrades = metaUpgrades;
            _canAfford = tower => _transactionService != null && CostOf(tower) > 0 && _transactionService.CanAffordBuild(_pendingNode, tower);

            if (_view != null)
            {
                _view.CardClicked += HandleCardClicked;
                _view.RerollClicked += HandleRerollClicked;
                _view.CloseClicked += HandleCloseClicked;
                _view.Hide();
            }
        }

        /// <summary>Intended caller: PlayerBuildNodeProximityController, once an Available node is charged to the
        /// cheapest tower (and again whenever the player comes back to a charged node).</summary>
        public void ShowForNode(BuildNode node)
        {
            if (_view == null || node == null || node.State != BuildNodeState.Available || _catalog == null)
            {
                return;
            }

            _pendingNode = node;
            _choosing = false;
            DealHand(false);
            _view.Show(BuildCards());
            RefreshEnergySummary();
            _view.SetGems(CurrencyFormatter.Format(_profile != null ? _profile.Gems : 0));
            _gameSpeed?.Pause();
            MaybeShowAdvancedTowerTip();
        }

        /// <summary>Energy changed while the panel is open (intended caller: LevelCompositionRoot's wallet hook) -
        /// the cards re-check what is affordable; one that just became affordable flashes. No re-deal.</summary>
        public void RefreshAffordability()
        {
            if (_pendingNode == null || _view == null || _choosing)
            {
                return;
            }

            _view.UpdateCards(BuildCards());
            RefreshEnergySummary();
        }

        // ------------------------------------------------------------------------------------------------ energy

        private int NodeEnergy => _transactionService != null ? _transactionService.GetDeposit(_pendingNode) : 0;
        private int BagEnergy => _transactionService != null ? _transactionService.CurrentWalletEnergy : 0;
        private int BagCapacity => _transactionService != null ? _transactionService.WalletCapacity : 0;

        /// <summary>What can be spent on a tower right now: everything already in the node plus everything carried
        /// (EnergyTowerTransactionService pays from the node first, then the bag).</summary>
        private int AvailableEnergy => NodeEnergy + BagEnergy;

        /// <summary>The most a player could ever bring to this node with the current Capacity: the node stores up to
        /// the priciest tower, and the player can also carry a full bag. Only a price above this needs Capacity.</summary>
        private int MaxReachableEnergy => Mathf.Max(MostExpensiveBuildCost(), NodeEnergy) + BagCapacity;

        private int CostOf(TowerDefinition tower)
        {
            return _transactionService != null ? _transactionService.GetBuildCost(tower) : 0;
        }

        private TowerAffordability StateOf(TowerDefinition tower, int cost, int available)
        {
            if (cost <= 0)
            {
                Debug.LogWarning($"[ChooseTower] {tower.name} has no Energy Cost on level 1 - it cannot be built for free.", tower);
                return TowerAffordability.Locked;
            }

            if (available >= cost)
            {
                return TowerAffordability.Affordable;
            }

            return cost > MaxReachableEnergy ? TowerAffordability.CapacityTooLow : TowerAffordability.NotEnoughEnergy;
        }

        private void RefreshEnergySummary()
        {
            _view?.SetEnergySummary(
                "Available " + AvailableEnergy,
                "Node " + NodeEnergy + " + Bag " + BagEnergy + "/" + BagCapacity);
        }

        // ------------------------------------------------------------------------------------------------ dealing

        /// <summary>The towers on offer this time: up to SlotCount different towers drawn at random from the level's
        /// catalog (its own build list plus any test-unlocked collection towers - see LevelCompositionRoot). At least
        /// one is affordable whenever one exists (in a random slot); the others stay random, often a stronger tower to
        /// save up for. Runs only when the panel opens or Refresh is tapped, never per frame.</summary>
        private void DealHand(bool reroll)
        {
            int slots = _view != null ? Mathf.Max(1, _view.SlotCount) : 3;
            _dealer.Deal(_catalog, slots, _canAfford, _hand, reroll);
            LogHand(reroll);
        }

        [System.Diagnostics.Conditional("UNITY_EDITOR"), System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
        private void LogHand(bool reroll)
        {
            var line = new System.Text.StringBuilder(reroll ? "[ChooseTower] Reroll. " : "[ChooseTower] ");
            line.Append("Available pool: ").Append(_dealer.PoolCount)
                .Append(" | Available Energy = ").Append(AvailableEnergy)
                .Append(" (node ").Append(NodeEnergy).Append(" + bag ").Append(BagEnergy).Append('/').Append(BagCapacity).Append(')');
            for (int i = 0; i < _hand.Count; i++)
            {
                TowerDefinition t = _hand[i];
                int cost = CostOf(t);
                TowerAffordability state = StateOf(t, cost, AvailableEnergy);
                line.Append(" | ").Append(t.DisplayName).Append(" cost ").Append(cost).Append(' ')
                    .Append(state == TowerAffordability.NotEnoughEnergy ? "need " + (cost - AvailableEnergy) : state.ToString());
            }

            Debug.Log(line.ToString());
        }

        /// <summary>One card per dealt tower, all data read from its TowerDefinition, the player's progression and the
        /// Energy on hand right now.</summary>
        private TowerChoiceCardData[] BuildCards()
        {
            if (_cards.Length != _hand.Count)
            {
                _cards = new TowerChoiceCardData[_hand.Count];
            }

            int available = AvailableEnergy;
            for (int i = 0; i < _hand.Count; i++)
            {
                TowerDefinition definition = _hand[i];
                bool canUpgrade = _metaUpgrades != null && _metaUpgrades.CanAffordNextLevel(definition);
                int cost = CostOf(definition);
                _cards[i] = new TowerChoiceCardData(definition.DisplayName, definition.CardTagline,
                    definition.CardPreviewSprite, definition.Rarity, definition.Element, definition.StatsTypeIcon,
                    LevelLabel(definition), canUpgrade, cost, available, StateOf(definition, cost, available));
            }

            return _cards;
        }

        /// <summary>"Lvl. 3" / "MAX" - the same label the Defense tab's Tower Collection prints.</summary>
        private string LevelLabel(TowerDefinition definition)
        {
            if (_metaUpgrades == null)
            {
                return null;
            }

            return _metaUpgrades.IsMaxLevel(definition)
                ? Defense.DefenseStrings.Max
                : string.Format(Defense.DefenseStrings.LevelFormat, _metaUpgrades.GetCurrentLevelIndex(definition) + 1);
        }

        // ------------------------------------------------------------------------------------------------ input

        /// <summary>The Refresh button (free, as it always was): one new hand, avoiding the exact previous set when the
        /// pool is big enough, then the cards swap with a short fade.</summary>
        private void HandleRerollClicked()
        {
            if (_pendingNode == null || _choosing)
            {
                return;
            }

            DealHand(true);
            _view.ShowRerolled(BuildCards());
            RefreshEnergySummary();
        }

        /// <summary>A card was tapped. Affordable (re-checked now, never trusting what the card showed): the tower is
        /// fixed, the card pops, then that exact TowerDefinition is built. Otherwise the card shakes and a toast says
        /// exactly what is missing.</summary>
        private void HandleCardClicked(int index)
        {
            if (_pendingNode == null || _choosing || index < 0 || index >= _hand.Count || _hand[index] == null)
            {
                return;
            }

            TowerDefinition chosen = _hand[index];
            int cost = CostOf(chosen);
            int available = AvailableEnergy;
            TowerAffordability state = StateOf(chosen, cost, available);
            if (state != TowerAffordability.Affordable || !_canAfford(chosen))
            {
                _view.PlayCardDenied(index);
                _view.ShowToast(DeniedMessage(state, cost, available));
                return;
            }

            _choosing = true;
            BuildNode node = _pendingNode;
            _view.PlayChosen(index, () =>
            {
                bool built = _transactionService != null && _transactionService.TryBuild(node, chosen);
                if (!built)
                {
                    // Energy or game state changed under the pop: stay open and say so.
                    _choosing = false;
                    _view.UpdateCards(BuildCards());
                    RefreshEnergySummary();
                    _view.ShowToast("Could not build - check your Energy");
                    return;
                }

                _pendingNode = null;
                _choosing = false;
                _view?.Hide();
                _gameSpeed?.Resume();
            });
        }

        private string DeniedMessage(TowerAffordability state, int cost, int available)
        {
            switch (state)
            {
                case TowerAffordability.CapacityTooLow:
                    return "Upgrade Energy Capacity to build this tower";
                case TowerAffordability.Locked:
                    return "This tower is locked";
                default:
                    int missing = Mathf.Max(0, cost - available);
                    return "Need " + missing + " more Energy\n<size=75%>Tap X, collect Energy from enemies, bring it to this node</size>";
            }
        }

        /// <summary>Continue: close without building. The node keeps every Energy already in it (up to the priciest
        /// tower) and the popup opens again when the player comes back.</summary>
        private void HandleCloseClicked()
        {
            if (_pendingNode == null || _choosing)
            {
                return;
            }

            _pendingNode = null;
            _view?.Hide();
            _gameSpeed?.Resume();
        }

        /// <summary>Once per profile: the first time a hand holds a tower the player cannot afford yet, explain that a
        /// node keeps its Energy and stronger towers just need more of it.</summary>
        private void MaybeShowAdvancedTowerTip()
        {
            if (_tipShownThisRun || (_profile != null && _profile.HasSeenTip(AdvancedTowerTip)))
            {
                return;
            }

            bool anyMissing = false;
            for (int i = 0; i < _cards.Length; i++)
            {
                anyMissing |= !_cards[i].Affordable;
            }

            if (!anyMissing)
            {
                return;
            }

            _tipShownThisRun = true;
            int storage = MostExpensiveBuildCost();
            _view.ShowTutorial("STRONGER TOWERS NEED MORE ENERGY",
                "Build a tower now - or tap X, collect more Energy from enemies and bring it back to this node.\n" +
                "This node keeps your Energy (up to " + storage + ").\n" +
                "<size=85%>Upgrade Capacity in battle to carry more at once.</size>",
                () => _profile?.MarkTipSeen(AdvancedTowerTip));
        }

        private void Unsubscribe()
        {
            if (_view != null)
            {
                _view.CardClicked -= HandleCardClicked;
                _view.RerollClicked -= HandleRerollClicked;
                _view.CloseClicked -= HandleCloseClicked;
            }
        }

        private void OnDestroy()
        {
            Unsubscribe();
        }
    }
}
