using System;
using System.Collections.Generic;
using System.Globalization;
using AlienDefense.Audio;
using AlienDefense.Core;
using AlienDefense.Meta;
using AlienDefense.Meta.Modifiers;
using AlienDefense.Meta.Research;
using AlienDefense.UI.Base;
using AlienDefense.UI.MainMenu;
using DG.Tweening;
using UnityEngine;

namespace AlienDefense.UI.Research
{
    /// <summary>Research Lab logic (BaseWorld > Research Center): category tabs, one card per research node with its
    /// level, effect now -> next, cost and the RESEARCH button, plus the player's resource strip. Spending and saving is
    /// ResearchService's job; this only asks and redraws. Refreshes on open and after each research - no Update.</summary>
    public sealed class ResearchPanelPresenter : MonoBehaviour
    {
        private static readonly string[] TabNames = { "BIOLOGY", "UFO TECH", "DEFENSE", "RESOURCES" };

        [SerializeField]
        private ResearchPanelView _view;

        [SerializeField]
        [Tooltip("Resource strip, left to right (MetaItem ids; \"coins\" = coins).")]
        private string[] _resourceIds = { "zombie_dna", "mutant_dna", "boss_core", "bio_sample", "scrap", ResearchService.CoinsId };

        [SerializeField]
        private Sprite _coinIcon;

        [Header("Audio (optional)")]
        [SerializeField]
        private AudioService _audio;

        [SerializeField]
        private AudioClip _researchClip;

        [SerializeField]
        private AudioClip _deniedClip;

        private ResearchService _research;
        private InventoryService _inventory;
        private UiViewPool<ResearchNodeCardView> _cards;
        private readonly List<ResearchNodeData> _visible = new List<ResearchNodeData>(16);
        private readonly List<KeyValuePair<string, int>> _costs = new List<KeyValuePair<string, int>>(4);
        private int _tab;
        private float _nextClickTime;
        private Action _openBuilding;
        private bool _bound;

        public bool IsAvailable => _research != null && _view != null;
        public bool IsOpen => _view != null && _view.IsOpen;

        /// <summary>true when the panel opened, false when it closed (BaseWorld hides its building bubbles meanwhile).</summary>
        public event Action<bool> OpenChanged;

        /// <param name="openBuilding">Opens the Research Center's own building popup (upgrade the building).</param>
        public void Initialize(ApplicationServices services, Action openBuilding)
        {
            Unbind();
            _research = services?.Research;
            _inventory = services?.Inventory;
            _openBuilding = openBuilding;
            if (_view == null)
            {
                Debug.LogError("[ResearchPanelPresenter] Missing ResearchPanelView reference.", this);
                return;
            }

            if (_cards == null && _view.CardTemplate != null)
            {
                _cards = new UiViewPool<ResearchNodeCardView>(_view.CardTemplate, _view.ListContent);
            }

            _view.CloseRequested += Close;
            _view.BuildingRequested += HandleBuildingRequested;
            _view.TabSelected += HandleTabSelected;
            _bound = true;
        }

        private void OnDestroy()
        {
            Unbind();
        }

        public void Open()
        {
            if (!IsAvailable)
            {
                Debug.LogWarning("[ResearchPanelPresenter] No ResearchService (MetaContentCatalog without a ResearchCatalog).", this);
                return;
            }

            Refresh();
            _view.Open();
            OpenChanged?.Invoke(true);
        }

        public void Close()
        {
            bool wasOpen = IsOpen;
            _view?.Close();
            if (wasOpen)
            {
                OpenChanged?.Invoke(false);
            }
        }

        /// <summary>Android back: closes the panel. True when it did.</summary>
        public bool TryHandleBack()
        {
            if (!IsOpen)
            {
                return false;
            }

            Close();
            return true;
        }

        public void Refresh()
        {
            if (!IsAvailable)
            {
                return;
            }

            ResearchCatalog catalog = _research.Catalog;
            int center = _research.CenterLevel;
            int perCenter = catalog.LevelsPerCenterLevel;
            string subtitle = center <= 0
                ? "Build the Research Center to start researching"
                : perCenter > 0
                    ? $"Research Center Lv {center}  -  research up to Lv {center * perCenter}"
                    : $"Research Center Lv {center}";
            _view.SetHeader("RESEARCH LAB", subtitle);

            RefreshResources();
            RefreshTabs();
            RefreshCards();
        }

        private void RefreshResources()
        {
            for (int i = 0; i < _view.ResourceSlotCount; i++)
            {
                string id = i < _resourceIds.Length ? _resourceIds[i] : null;
                _view.SetResource(i, GetIcon(id), id != null ? CurrencyFormatter.Format(_research.GetOwned(id)) : string.Empty);
            }
        }

        private void RefreshTabs()
        {
            for (int i = 0; i < _view.TabCount; i++)
            {
                _view.SetTab(i, i < TabNames.Length ? TabNames[i] : ((ResearchCategory)i).ToString(), i == _tab, HasAvailable((ResearchCategory)i));
            }
        }

        private bool HasAvailable(ResearchCategory category)
        {
            ResearchNodeData[] nodes = _research.Catalog.Nodes;
            for (int i = 0; i < nodes.Length; i++)
            {
                if (nodes[i] != null && nodes[i].Category == category && _research.Evaluate(nodes[i]).State == ResearchState.Available)
                {
                    return true;
                }
            }

            return false;
        }

        private void RefreshCards()
        {
            if (_cards == null)
            {
                return;
            }

            _visible.Clear();
            ResearchNodeData[] nodes = _research.Catalog.Nodes;
            for (int i = 0; i < nodes.Length; i++)
            {
                if (nodes[i] != null && (int)nodes[i].Category == _tab)
                {
                    _visible.Add(nodes[i]);
                }
            }

            _cards.Begin();
            for (int i = 0; i < _visible.Count; i++)
            {
                ResearchNodeCardView card = _cards.Take();
                card.transform.SetSiblingIndex(i);
                Bind(card, _visible[i]);
            }

            _cards.End();
        }

        private void Bind(ResearchNodeCardView card, ResearchNodeData node)
        {
            ResearchCheck check = _research.Evaluate(node);
            card.SetInfo(node.Icon, node.DisplayName, check.Level, node.MaxLevel, BuildEffectText(node, check.Level));

            card.ClearCosts();
            if (check.State != ResearchState.Maxed)
            {
                _research.GetCosts(node, check.Level + 1, _costs);
                for (int i = 0; i < _costs.Count; i++)
                {
                    int owned = _research.GetOwned(_costs[i].Key);
                    card.SetCost(i, GetIcon(_costs[i].Key), CurrencyFormatter.Format(_costs[i].Value), owned >= _costs[i].Value);
                }
            }

            switch (check.State)
            {
                case ResearchState.Available:
                    card.SetAction(true, check.Level == 0 ? "RESEARCH" : "UPGRADE", string.Empty, () => HandleResearch(node, card));
                    break;
                case ResearchState.Maxed:
                    card.SetAction(false, "MAX", string.Empty, null);
                    break;
                case ResearchState.NotAffordable:
                    card.SetAction(false, check.Level == 0 ? "RESEARCH" : "UPGRADE", "Not enough resources", null);
                    break;
                default:
                    card.SetAction(false, "LOCKED", "Needs " + check.Reason, null);
                    break;
            }
        }

        private string BuildEffectText(ResearchNodeData node, int level)
        {
            ResearchEffect[] effects = node.Effects;
            if (effects.Length == 0)
            {
                return node.Description;
            }

            var text = new System.Text.StringBuilder(64);
            for (int i = 0; i < effects.Length; i++)
            {
                ResearchEffect effect = effects[i];
                if (i > 0)
                {
                    text.Append('\n');
                }

                text.Append(_research.Catalog.GetStatLabel(effect.Stat)).Append("  ");
                text.Append(FormatValue(effect, ResearchService.EffectValue(effect, level)));
                if (level < node.MaxLevel)
                {
                    text.Append("  <color=#2EAD4B>> ").Append(FormatValue(effect, ResearchService.EffectValue(effect, level + 1))).Append("</color>");
                }
            }

            return text.ToString();
        }

        private static string FormatValue(ResearchEffect effect, float value)
        {
            if (effect.Op == ModifierOp.Flat)
            {
                return "+" + value.ToString("0.#", CultureInfo.InvariantCulture);
            }

            return "+" + (value * 100f).ToString("0.#", CultureInfo.InvariantCulture) + "%";
        }

        private void HandleResearch(ResearchNodeData node, ResearchNodeCardView card)
        {
            // Guards a double tap from buying two levels by accident.
            if (Time.unscaledTime < _nextClickTime)
            {
                return;
            }

            _nextClickTime = Time.unscaledTime + 0.3f;
            if (_research.TryResearch(node))
            {
                _audio?.PlaySfx(_researchClip);
                _inventory?.NotifyChanged(); // HUD / Inventory see the spent materials
                Refresh();
                Transform cardTransform = card.transform;
                cardTransform.DOKill();
                cardTransform.localScale = Vector3.one;
                cardTransform.DOPunchScale(Vector3.one * 0.06f, 0.25f, 6, 0.6f).SetUpdate(true).SetLink(card.gameObject);
            }
            else
            {
                _audio?.PlaySfx(_deniedClip);
                Refresh();
            }
        }

        private void HandleTabSelected(int tab)
        {
            if (tab == _tab)
            {
                return;
            }

            _tab = tab;
            RefreshTabs();
            RefreshCards();
        }

        private void HandleBuildingRequested()
        {
            Close();
            _openBuilding?.Invoke();
        }

        private Sprite GetIcon(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return null;
            }

            if (id == ResearchService.CoinsId)
            {
                return _coinIcon;
            }

            return _inventory != null && _inventory.TryGetDefinition(id, out MetaItemDefinition definition) ? definition.Icon : null;
        }

        private void Unbind()
        {
            if (!_bound || _view == null)
            {
                return;
            }

            _view.CloseRequested -= Close;
            _view.BuildingRequested -= HandleBuildingRequested;
            _view.TabSelected -= HandleTabSelected;
            _bound = false;
        }
    }
}
