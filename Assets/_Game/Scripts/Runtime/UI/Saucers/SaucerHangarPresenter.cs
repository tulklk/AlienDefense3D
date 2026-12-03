using System.Collections.Generic;
using AlienDefense.Core;
using AlienDefense.Meta.Saucers;
using AlienDefense.Save;
using AlienDefense.UI.Profile;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Saucers
{
    /// <summary>Galactic Saucer Hangar logic (Inventory > Saucers card).
    /// - Selecting a card previews that saucer live on the shared menu UFO (ProfileUfoPreviewController: one camera,
    ///   one RenderTexture, one hull instance; turntable spin + drag to rotate while the Hangar is open) - selection never
    ///   changes the saved equipment.
    /// - EQUIP (owned) is free. UNLOCK / UPGRADE open a popup with the saucer's Saucer Card progress; confirming calls
    ///   SaucerService, which refuses while the card economy is not approved (nothing is spent) and is all-or-nothing +
    ///   re-entry guarded when it is. Success plays the reveal.
    /// - Abilities show as concepts (CONCEPT tag) until SaucerProgressionConfig.AbilitiesApproved.
    /// Closing restores the equipped look and hands the preview back to the Inventory image. Event-driven, no Update.</summary>
    public sealed class SaucerHangarPresenter : MonoBehaviour
    {
        private static readonly Color EquipColor = new Color(0.27f, 0.78f, 0.3f);
        private static readonly Color EquippedColor = new Color(0.42f, 0.5f, 0.62f);
        private static readonly Color UnlockColor = new Color(0.98f, 0.62f, 0.14f);
        private const float PreviewFrameFill = 1.25f;
        private const float TurntableSpeed = 14f;

        private enum PopupMode { None, Unlock, Upgrade }

        [SerializeField] private SaucerHangarView _view;
        [SerializeField] private ProfileUfoPreviewController _ufoPreview;
        [SerializeField, Tooltip("The Inventory UFO image: the preview goes back there on close.")]
        private RawImage _returnPreviewTarget;
        [SerializeField, Tooltip("The Inventory's Saucers card (opens the Hangar).")]
        private Button _opener;
        [SerializeField, Tooltip("UFO Evolution panel (bottom tab). Independent of saucer stars.")]
        private AlienDefense.UI.UfoEvolution.UfoEvolutionPanelPresenter _evolutionPanel;

        private SaucerService _saucers;
        private PlayerProfileService _profile;
        private readonly List<SaucerCardView> _cards = new List<SaucerCardView>();
        private SaucerDefinition _selected;
        private PopupMode _popupMode;
        private float _previousFrameFill;
        private bool _bound;
        private bool _transaction;

        public bool IsOpen => _view != null && _view.IsOpen;
        public SaucerDefinition Selected => _selected;
        public SaucerService Service => _saucers;

        public void Initialize(ApplicationServices services)
        {
            Unbind();
            _saucers = services?.Saucers;
            _profile = services?.PlayerProfileService;
            if (_view == null) return;
            _view.Close();
            if (_saucers == null)
            {
                if (_opener != null) _opener.interactable = false;
                return;
            }

            _view.CloseRequested += Close;
            _view.EvolutionRequested += OpenEvolution;
            _view.ActionRequested += HandleAction;
            _view.UpgradeRequested += OpenUpgradePopup;
            _view.PopupCloseRequested += ClosePopup;
            _view.PopupConfirmRequested += HandleConfirm;
            _view.RevealEquipRequested += EquipFromReveal;
            _saucers.Changed += Refresh;
            if (_opener != null) _opener.onClick.AddListener(Open);
            BuildCards();
            _bound = true;
        }

        private void BuildCards()
        {
            foreach (SaucerCardView c in _cards) if (c != null) Destroy(c.gameObject);
            _cards.Clear();
            if (_view.CardTemplate == null || _view.Grid == null) return;
            _view.CardTemplate.gameObject.SetActive(false);
            foreach (SaucerDefinition saucer in _saucers.Catalog.Saucers)
            {
                if (saucer == null) continue;
                SaucerCardView card = Instantiate(_view.CardTemplate, _view.Grid); // once - cells are reused on every refresh
                card.name = "Card_" + saucer.Id;
                card.gameObject.SetActive(true);
                SaucerDefinition captured = saucer;
                card.Clicked += () => Select(captured);
                _cards.Add(card);
            }
        }

        // ------------------------------------------------------------------ open / close

        public void Open()
        {
            if (_saucers == null || _view == null) return;
            _selected = _saucers.Equipped;
            _view.Open();
            if (_ufoPreview != null && _view.Preview != null)
            {
                _previousFrameFill = _ufoPreview.FrameFillOverride;
                _ufoPreview.ApplySaucer(_selected);
                _ufoPreview.SetFrameFillOverride(PreviewFrameFill);
                _ufoPreview.SetShowcaseSpin(TurntableSpeed);
                _ufoPreview.ShowBeamPreview(_selected);
                _ufoPreview.ShowOn(_view.Preview);
            }

            if (_view.Scroll != null) _view.Scroll.verticalNormalizedPosition = 1f;
            Refresh();
        }

        public void Close()
        {
            if (!IsOpen) return;
            _popupMode = PopupMode.None;
            _view.Close();
            if (_ufoPreview != null)
            {
                _ufoPreview.SetShowcaseSpin(0f);
                _ufoPreview.ShowBeamPreview(null); // beam preview is Hangar-only
                _ufoPreview.ApplySaucer(_saucers?.Equipped); // the preview selection never sticks
                _ufoPreview.SetFrameFillOverride(_previousFrameFill);
                _ufoPreview.HideFrom(_view.Preview); // preview camera stops unless another screen shows it
                if (_returnPreviewTarget != null && _returnPreviewTarget.isActiveAndEnabled) _ufoPreview.ShowOn(_returnPreviewTarget);
            }
        }

        /// <summary>Android back: reveal, then popup, then the Hangar.</summary>
        public bool TryHandleBack()
        {
            if (!IsOpen) return false;
            if (_view.IsRevealOpen) { _view.HideReveal(); return true; }
            if (_view.IsPopupOpen) { ClosePopup(); return true; }
            Close();
            return true;
        }

        private void OpenEvolution()
        {
            Close();
            if (_evolutionPanel != null && _evolutionPanel.IsAvailable) _evolutionPanel.Open();
        }

        // ------------------------------------------------------------------ selection + actions

        public void Select(SaucerDefinition saucer)
        {
            if (saucer == null || saucer == _selected) return;
            _selected = saucer;
            if (_ufoPreview != null)
            {
                _ufoPreview.ApplySaucer(saucer); // preview only (locked saucers too)
                _ufoPreview.ShowBeamPreview(saucer); // its tractor beam too
                _ufoPreview.PlaySwapPop();
            }

            Refresh();
        }

        private void HandleAction()
        {
            if (_selected == null || _saucers == null) return;
            if (_saucers.IsOwned(_selected))
            {
                _saucers.Equip(_selected.Id); // free; refused for anything not owned
                return;
            }

            _popupMode = PopupMode.Unlock;
            RefreshPopup();
        }

        private void OpenUpgradePopup()
        {
            if (_selected == null || _saucers == null || !_saucers.IsOwned(_selected)) return;
            _popupMode = PopupMode.Upgrade;
            RefreshPopup();
        }

        private void ClosePopup()
        {
            _popupMode = PopupMode.None;
            _view.HidePopup();
        }

        private void HandleConfirm()
        {
            if (_selected == null || _saucers == null || _transaction) return; // double tap guard (the service guards too)
            _transaction = true;
            _view.SetPopupBusy(true);
            SaucerDefinition saucer = _selected;
            SaucerActionResult result;
            try
            {
                result = _popupMode == PopupMode.Upgrade ? _saucers.TryUpgradeStar(saucer.Id) : _saucers.TryUnlock(saucer.Id);
            }
            finally
            {
                _transaction = false;
            }

            if (result == SaucerActionResult.Success)
            {
                bool unlocked = _popupMode == PopupMode.Unlock;
                ClosePopup();
                _view.PlayReveal(unlocked ? "SAUCER UNLOCKED" : "STAR UPGRADE", saucer.DisplayName, saucer.CardArt, SaucerDefinition.RarityColor(saucer.Rarity),
                    _saucers.GetStars(saucer), unlocked && !_saucers.IsEquipped(saucer));
                Refresh();
                return;
            }

            RefreshPopup(); // shows the exact reason (not approved / missing cards / max)
        }

        private void EquipFromReveal()
        {
            if (_selected != null) _saucers?.Equip(_selected.Id);
            _view.HideReveal();
        }

        // ------------------------------------------------------------------ refresh

        private void Refresh()
        {
            if (_saucers == null || _view == null || !IsOpen) return;
            if (_selected == null) _selected = _saucers.Equipped;
            if (_profile != null) _view.SetWallet(_profile.MetaCurrency, _profile.Gems);
            _view.SetOwnedCount(_saucers.OwnedCount, _saucers.Catalog.Count);
            int i = 0;
            foreach (SaucerDefinition saucer in _saucers.Catalog.Saucers)
            {
                if (saucer == null || i >= _cards.Count) continue;
                _cards[i++].Set(saucer, CardState(saucer));
            }

            bool owned = _saucers.IsOwned(_selected);
            bool equipped = _saucers.IsEquipped(_selected);
            int stars = _saucers.GetStars(_selected);
            Color rarity = SaucerDefinition.RarityColor(_selected.Rarity);
            string status = equipped ? "EQUIPPED" : owned ? "OWNED" : "LOCKED";
            Color statusColor = equipped ? new Color(0.5f, 1f, 0.55f) : owned ? new Color(0.75f, 0.9f, 1f) : new Color(1f, 0.75f, 0.45f);
            _view.SetDetail(_selected.DisplayName, SaucerDefinition.RarityLabel(_selected.Rarity), rarity, _selected.Specialization, status, statusColor);
            _view.SetStars(owned ? stars : 0, owned);
            bool concept = !_saucers.AbilitiesApproved;
            for (int a = 0; a < _view.AbilityRowCount; a++)
            {
                SaucerAbilityRowView row = _view.GetAbilityRow(a);
                if (row == null) continue;
                bool has = a < _selected.Abilities.Count;
                row.gameObject.SetActive(has);
                if (has)
                {
                    SaucerAbility ability = _selected.Abilities[a];
                    row.Set(ability, owned && stars >= ability.StarRequired, concept);
                }
            }

            if (equipped) _view.SetAction("EQUIPPED", EquippedColor, false);
            else if (owned) _view.SetAction("EQUIP", EquipColor, true);
            else _view.SetAction("UNLOCK", UnlockColor, true);
            bool canGrow = owned && stars < SaucerProgressionConfig.MaxStars;
            _view.SetUpgrade(canGrow, owned && stars >= SaucerProgressionConfig.MaxStars ? "MAX" : "UPGRADE");
            if (_popupMode != PopupMode.None) RefreshPopup();
        }

        private SaucerCardState CardState(SaucerDefinition saucer)
        {
            bool owned = _saucers.IsOwned(saucer);
            int stars = _saucers.GetStars(saucer);
            return new SaucerCardState
            {
                Owned = owned,
                Equipped = _saucers.IsEquipped(saucer),
                Selected = saucer == _selected,
                Stars = stars,
                Cards = _saucers.GetCardCount(saucer),
                CardsGoal = _saucers.CurrentGoalCards(saucer),
                Max = owned && stars >= SaucerProgressionConfig.MaxStars,
                Ready = owned ? _saucers.CanUpgradeStar(saucer) : _saucers.CanUnlock(saucer),
            };
        }

        private void RefreshPopup()
        {
            if (_selected == null || _popupMode == PopupMode.None) return;
            SaucerDefinition s = _selected;
            bool upgrade = _popupMode == PopupMode.Upgrade;
            int stars = _saucers.GetStars(s);
            int have = _saucers.GetCardCount(s);
            int need = upgrade ? _saucers.NextStarCardsRequired(s) : _saucers.UnlockCardsRequired(s);
            bool max = upgrade && stars >= SaucerProgressionConfig.MaxStars;
            bool approved = _saucers.EconomyApproved;
            bool can = !max && approved && have >= need && need > 0;
            string message;
            if (max) message = "This saucer is already at 5 stars.";
            else if (!approved) message = "Saucer Card " + (upgrade ? "upgrades" : "unlocks") + " are coming soon. Nothing will be spent.";
            else if (have < need) message = "You need " + (need - have) + " more " + s.DisplayName + " Cards.";
            else message = upgrade ? "Spend " + need + " cards to reach " + (stars + 1) + " stars." : "Spend " + need + " cards to unlock this saucer.";

            SaucerAbility next = default;
            bool showAbility = false;
            int target = upgrade ? stars + 1 : 1;
            foreach (SaucerAbility a in s.Abilities)
            {
                if (a.StarRequired == target) { next = a; showAbility = true; }
            }

            _view.ShowPopup(new SaucerHangarView.PopupContent
            {
                Title = upgrade ? "UPGRADE SAUCER" : "UNLOCK SAUCER",
                Name = s.DisplayName,
                Rarity = SaucerDefinition.RarityLabel(s.Rarity),
                RarityColor = SaucerDefinition.RarityColor(s.Rarity),
                Art = s.CardArt,
                Fill = need > 0 ? have / (float)need : 1f,
                Progress = max ? "MAX" : have + " / " + need,
                Message = message,
                Stars = upgrade ? (max ? "5 / 5 stars" : stars + "  >  " + (stars + 1) + " stars") : "Unlocks at 1 star",
                ShowAbility = showAbility && !max,
                AbilityIcon = next.Icon,
                AbilityName = showAbility ? "New: " + next.DisplayName + (_saucers.AbilitiesApproved ? string.Empty : " (concept)") : string.Empty,
                Confirm = max ? "MAX" : !approved ? "COMING SOON" : upgrade ? "UPGRADE" : "UNLOCK",
                CanConfirm = can,
            });
        }

        // ------------------------------------------------------------------ lifecycle

        private void Unbind()
        {
            if (!_bound) return;
            _bound = false;
            if (_view != null)
            {
                _view.CloseRequested -= Close;
                _view.EvolutionRequested -= OpenEvolution;
                _view.ActionRequested -= HandleAction;
                _view.UpgradeRequested -= OpenUpgradePopup;
                _view.PopupCloseRequested -= ClosePopup;
                _view.PopupConfirmRequested -= HandleConfirm;
                _view.RevealEquipRequested -= EquipFromReveal;
            }

            if (_saucers != null) _saucers.Changed -= Refresh;
            if (_opener != null) _opener.onClick.RemoveListener(Open);
        }

        private void OnDestroy() => Unbind();

        private void OnDisable()
        {
            if (IsOpen) Close();
        }
    }
}
