using System;
using System.Collections.Generic;
using System.Text;
using AlienDefense.Audio;
using AlienDefense.Core;
using AlienDefense.Meta;
using AlienDefense.Meta.Evolution;
using AlienDefense.Meta.Modifiers;
using AlienDefense.UI.MainMenu;
using AlienDefense.UI.Profile;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.UfoEvolution
{
    /// <summary>UFO Evolution logic (Inventory > EVOLVE): the tree of stages with their state, the selected stage's
    /// bonuses / cost / requirement and the EVOLVE button, the resource strip, and the live 3D preview (the garage UFO
    /// borrowed from the Inventory, showing the selected stage while the panel is open). Rules, spending and saving
    /// are UfoEvolutionService's job. Event-driven, no Update.
    ///
    /// Branch stages are permanent and exclusive, so EVOLVE on a branch asks for a second tap (CONFIRM) first.</summary>
    public sealed class UfoEvolutionPanelPresenter : MonoBehaviour
    {
        private static readonly Color CurrentColor = new Color(0.30f, 0.78f, 0.27f);
        private static readonly Color OwnedColor = new Color(0.79f, 0.94f, 0.77f);
        private static readonly Color AvailableColor = new Color(0.23f, 0.51f, 0.96f);
        private static readonly Color NeedResourcesColor = new Color(0.86f, 0.91f, 0.98f);
        private static readonly Color LockedColor = new Color(0.84f, 0.86f, 0.89f);
        private static readonly Color ClosedColor = new Color(0.72f, 0.75f, 0.79f);
        private static readonly Color DarkText = new Color(0.14f, 0.2f, 0.29f);
        private static readonly Color GreenText = new Color(0.12f, 0.5f, 0.16f);

        /// <summary>Looser than the garage framing so rings and blades stay inside the panel preview.</summary>
        private const float PreviewFrameFill = 1.3f;

        [SerializeField]
        private UfoEvolutionPanelView _view;

        [SerializeField]
        [Tooltip("The garage UFO preview (shared with Profile / Inventory).")]
        private ProfileUfoPreviewController _ufoPreview;

        [SerializeField]
        [Tooltip("The Inventory's UFO image: the preview goes back there when the panel closes.")]
        private RawImage _returnPreviewTarget;

        [SerializeField]
        [Tooltip("Resource strip, left to right (MetaItem ids; \"coins\" = coins).")]
        private string[] _resourceIds = { "zombie_dna", "mutant_dna", "boss_core", "bio_sample", "scrap", UfoEvolutionService.CoinsId };

        [SerializeField]
        private Sprite _coinIcon;

        [Header("Audio (optional)")]
        [SerializeField]
        private AudioService _audio;

        [SerializeField]
        private AudioClip _evolveClip;

        [SerializeField]
        private AudioClip _deniedClip;

        private UfoEvolutionService _evolution;
        private InventoryService _inventory;
        private readonly List<KeyValuePair<string, int>> _costs = new List<KeyValuePair<string, int>>(5);
        private readonly StringBuilder _text = new StringBuilder(128);
        private UfoEvolutionData _selected;
        private UfoEvolutionData _confirming;
        private float _confirmUntil;
        private float _nextClickTime;
        private float _previousFrameFill;
        private bool _bound;
        private Action[] _nodeHandlers = Array.Empty<Action>();

        public bool IsAvailable => _evolution != null && _view != null && _evolution.Catalog != null;
        public bool IsOpen => _view != null && _view.IsOpen;

        public void Initialize(ApplicationServices services)
        {
            Unbind();
            _evolution = services?.UfoEvolution;
            _inventory = services?.Inventory;
            if (_view == null)
            {
                Debug.LogError("[UfoEvolutionPanelPresenter] Missing UfoEvolutionPanelView reference.", this);
                return;
            }

            _view.CloseRequested += Close;
            _view.OpenRequested += Open;
            _view.ActionRequested += HandleAction;
            _nodeHandlers = new Action[_view.NodeCount];
            for (int i = 0; i < _view.NodeCount; i++)
            {
                int index = i;
                _nodeHandlers[i] = () => Select(index);
                UfoEvolutionNodeView node = _view.GetNode(i);
                if (node != null)
                {
                    node.Clicked += _nodeHandlers[i];
                }
            }

            if (_inventory != null)
            {
                _inventory.Changed += RefreshOpener;
            }

            _bound = true;
            _view.Close();

            // The menu UFO shows the stage already reached (Profile and Inventory previews).
            _ufoPreview?.ApplyEvolution(_evolution?.Current);
            RefreshOpener();
        }

        private void OnEnable()
        {
            RefreshOpener();
        }

        private void OnDisable()
        {
            if (IsOpen)
            {
                Close();
            }
        }

        private void OnDestroy()
        {
            Unbind();
        }

        public void Open()
        {
            if (!IsAvailable)
            {
                Debug.LogWarning("[UfoEvolutionPanelPresenter] No UfoEvolutionService (MetaContentCatalog without a UfoEvolutionCatalog).", this);
                return;
            }

            _confirming = null;
            _selected = PickDefaultSelection();
            _view.Open();
            if (_ufoPreview != null && _view.Preview != null)
            {
                _ufoPreview.ApplyEvolution(_selected);
                _previousFrameFill = _ufoPreview.FrameFillOverride; // the Inventory's fit, put back on close
                _ufoPreview.SetFrameFillOverride(PreviewFrameFill);
                _ufoPreview.ShowOn(_view.Preview);
            }

            Refresh();
        }

        public void Close()
        {
            if (!IsOpen)
            {
                return;
            }

            _view.Close();
            _confirming = null;
            if (_ufoPreview != null)
            {
                _ufoPreview.ApplyEvolution(_evolution?.Current);
                _ufoPreview.SetFrameFillOverride(_previousFrameFill);
                _ufoPreview.HideFrom(_view.Preview);
                if (_returnPreviewTarget != null && _returnPreviewTarget.isActiveAndEnabled)
                {
                    _ufoPreview.ShowOn(_returnPreviewTarget);
                }
            }

            RefreshOpener();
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

        private void Refresh()
        {
            if (!IsAvailable)
            {
                return;
            }

            UfoEvolutionData current = _evolution.Current;
            string currentName = current != null ? current.DisplayName : "UFO";
            _view.SetHeader("UFO EVOLUTION", $"Current: {currentName}   -   Player Lv {_evolution.PlayerLevel}");
            RefreshResources();
            RefreshNodes();
            RefreshDetail();
        }

        private void RefreshResources()
        {
            for (int i = 0; i < _view.ResourceSlotCount; i++)
            {
                string id = i < _resourceIds.Length ? _resourceIds[i] : null;
                _view.SetResource(i, GetIcon(id), id != null ? CurrencyFormatter.Format(_evolution.GetOwned(id)) : string.Empty);
            }
        }

        private void RefreshNodes()
        {
            UfoEvolutionData[] list = _evolution.Catalog.Evolutions;
            for (int i = 0; i < _view.NodeCount; i++)
            {
                UfoEvolutionNodeView node = _view.GetNode(i);
                if (node == null)
                {
                    continue;
                }

                UfoEvolutionData evolution = i < list.Length ? list[i] : null;
                node.SetVisible(evolution != null);
                if (evolution == null)
                {
                    continue;
                }

                UfoEvolutionCheck check = _evolution.Evaluate(evolution);
                GetNodeStyle(check.State, evolution, out Color background, out Color badgeColor, out string badge, out bool dim);
                node.Set(evolution.PreviewSprite, evolution.DisplayName, badge, background, badgeColor, dim,
                    evolution == _selected, check.State == UfoEvolutionState.Available);
            }
        }

        private static void GetNodeStyle(UfoEvolutionState state, UfoEvolutionData evolution, out Color background,
            out Color badgeColor, out string badge, out bool dim)
        {
            dim = false;
            badgeColor = DarkText;
            switch (state)
            {
                case UfoEvolutionState.Current:
                    background = CurrentColor;
                    badgeColor = Color.white;
                    badge = "CURRENT";
                    break;
                case UfoEvolutionState.Owned:
                    background = OwnedColor;
                    badgeColor = GreenText;
                    badge = "EVOLVED";
                    break;
                case UfoEvolutionState.Available:
                    background = AvailableColor;
                    badgeColor = Color.white;
                    badge = "READY";
                    break;
                case UfoEvolutionState.NotAffordable:
                    background = NeedResourcesColor;
                    badge = "Lv " + evolution.RequiredPlayerLevel;
                    break;
                case UfoEvolutionState.LockedLevel:
                    background = LockedColor;
                    badge = "Lv " + evolution.RequiredPlayerLevel;
                    dim = true;
                    break;
                case UfoEvolutionState.BranchTaken:
                    background = ClosedColor;
                    badge = "CLOSED";
                    dim = true;
                    break;
                default:
                    background = LockedColor;
                    badge = "LOCKED";
                    dim = true;
                    break;
            }
        }

        private void RefreshDetail()
        {
            _view.ClearCosts();
            if (_selected == null)
            {
                _view.SetDetail(string.Empty, string.Empty, string.Empty);
                _view.SetAction(false, false, string.Empty, string.Empty);
                return;
            }

            UfoEvolutionCheck check = _evolution.Evaluate(_selected);
            bool isCurrent = check.State == UfoEvolutionState.Current;
            _view.SetPreviewLabel(isCurrent ? "CURRENT FORM" : "PREVIEW: " + _selected.DisplayName.ToUpperInvariant());

            _text.Clear();
            if (_selected.Modifiers.Length == 0)
            {
                _text.Append(string.IsNullOrEmpty(_selected.Description) ? "Starting UFO - no bonus yet." : _selected.Description);
            }
            else
            {
                MetaStatText.AppendLines(_selected.Modifiers, _text);
            }

            string skill = string.IsNullOrEmpty(_selected.SkillName)
                ? string.Empty
                : $"<b>{_selected.SkillName}</b> (branch skill, coming later): {_selected.SkillDescription}";
            _view.SetDetail(_selected.DisplayName, _text.ToString(), skill);

            bool showCosts = check.State != UfoEvolutionState.Current && check.State != UfoEvolutionState.Owned;
            if (showCosts)
            {
                _evolution.GetCosts(_selected, _costs);
                for (int i = 0; i < _costs.Count; i++)
                {
                    _view.SetCost(i, GetIcon(_costs[i].Key), CurrencyFormatter.Format(_costs[i].Value),
                        _evolution.GetOwned(_costs[i].Key) >= _costs[i].Value);
                }
            }

            switch (check.State)
            {
                case UfoEvolutionState.Current:
                    _view.SetAction(false, false, string.Empty, "<color=#2EAD4B>Your UFO is this form now</color>");
                    break;
                case UfoEvolutionState.Owned:
                    _view.SetAction(false, false, string.Empty, "<color=#2EAD4B>Evolved - bonus still active</color>");
                    break;
                case UfoEvolutionState.Available:
                    bool confirming = _confirming == _selected && Time.unscaledTime < _confirmUntil;
                    _view.SetAction(true, true, confirming ? "CONFIRM" : "EVOLVE",
                        _selected.IsBranch ? "A path is permanent - the other two close" : string.Empty);
                    break;
                case UfoEvolutionState.NotAffordable:
                    _view.SetAction(true, false, "EVOLVE", "Not enough resources");
                    break;
                case UfoEvolutionState.LockedLevel:
                    _view.SetAction(true, false, "LOCKED", "Needs " + check.Reason);
                    break;
                default:
                    _view.SetAction(true, false, "LOCKED", check.Reason);
                    break;
            }
        }

        private void Select(int index)
        {
            UfoEvolutionData[] list = _evolution != null && _evolution.Catalog != null ? _evolution.Catalog.Evolutions : null;
            if (list == null || index < 0 || index >= list.Length || list[index] == null || list[index] == _selected)
            {
                return;
            }

            _selected = list[index];
            _confirming = null;
            _ufoPreview?.ApplyEvolution(_selected);
            RefreshNodes();
            RefreshDetail();
        }

        private void HandleAction()
        {
            // Guards a double tap from evolving (or confirming) twice by accident.
            if (_selected == null || Time.unscaledTime < _nextClickTime)
            {
                return;
            }

            _nextClickTime = Time.unscaledTime + 0.3f;
            if (_selected.IsBranch && (_confirming != _selected || Time.unscaledTime >= _confirmUntil))
            {
                _confirming = _selected;
                _confirmUntil = Time.unscaledTime + 4f;
                RefreshDetail();
                return;
            }

            _confirming = null;
            if (_evolution.TryEvolve(_selected))
            {
                _audio?.PlaySfx(_evolveClip);
                _inventory?.NotifyChanged(); // HUD / Inventory see the spent materials
                _ufoPreview?.ApplyEvolution(_selected);
                Refresh();
                RectTransform action = _view.Preview != null ? _view.Preview.rectTransform : null;
                if (action != null)
                {
                    action.DOKill();
                    action.localScale = Vector3.one;
                    action.DOPunchScale(Vector3.one * 0.08f, 0.35f, 6, 0.6f).SetUpdate(true).SetLink(action.gameObject);
                }
            }
            else
            {
                _audio?.PlaySfx(_deniedClip);
                Refresh();
            }
        }

        /// <summary>The next stage to evolve (first one that is not reached and not closed), else the current one.</summary>
        private UfoEvolutionData PickDefaultSelection()
        {
            UfoEvolutionData[] list = _evolution.Catalog.Evolutions;
            for (int i = 0; i < list.Length; i++)
            {
                if (list[i] == null)
                {
                    continue;
                }

                UfoEvolutionState state = _evolution.Evaluate(list[i]).State;
                if (state == UfoEvolutionState.Available || state == UfoEvolutionState.NotAffordable || state == UfoEvolutionState.LockedLevel)
                {
                    return list[i];
                }
            }

            return _evolution.Current;
        }

        private void RefreshOpener()
        {
            if (_view == null)
            {
                return;
            }

            if (!IsAvailable)
            {
                _view.SetOpener(false, string.Empty, false);
                return;
            }

            _view.SetOpener(true, "EVOLVE", _evolution.HasAvailableEvolution());
        }

        private Sprite GetIcon(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return null;
            }

            if (id == UfoEvolutionService.CoinsId)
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
            _view.OpenRequested -= Open;
            _view.ActionRequested -= HandleAction;
            for (int i = 0; i < _nodeHandlers.Length; i++)
            {
                UfoEvolutionNodeView node = _view.GetNode(i);
                if (node != null)
                {
                    node.Clicked -= _nodeHandlers[i];
                }
            }

            if (_inventory != null)
            {
                _inventory.Changed -= RefreshOpener;
            }

            _bound = false;
        }
    }
}
