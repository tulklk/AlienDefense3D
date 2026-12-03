using System.Collections.Generic;
using System.Globalization;
using AlienDefense.Core;
using AlienDefense.Meta;
using AlienDefense.Towers;
using AlienDefense.UI.Base;
using AlienDefense.UI.MainMenu;
using DG.Tweening;
using UnityEngine;

namespace AlienDefense.UI.Defense
{
    // Intentionally NOT IApplicationServicesReceiver — see BaseScreenPresenter's doc comment: only one such
    // receiver per loaded scene gets pushed services, and MainMenuPresenter must be the one that wins that slot.
    // Services instead cascade in explicitly via MenuShellPresenter.Initialize.
    /// <summary>Drives the Defense tab: the Tower Collection grid (the UFO Base first, then every tower of the
    /// TowerCatalog), the upgrade card inventory and the detail popup with its level-up / unlock flow. All numbers
    /// come from TowerDefinition, DefenseMetaConfig, PlayerProfileService and InventoryService; spending goes
    /// through TowerMetaUpgradeService, BaseDefenseUpgradeService and TowerUnlockService - never from a view.</summary>
    public sealed class DefenseScreenPresenter : MonoBehaviour
    {
        [SerializeField]
        private DefenseScreenView _view;

        [SerializeField]
        [Tooltip("Legacy (the old unlock list's card). Unused by the Tower Collection; kept for the old scaffolder.")]
        private TowerUnlockCardView _cardPrefab;

        [SerializeField]
        private MenuShellPresenter _menuShell;

        [SerializeField]
        private TowerDetailPopupView _popup;

        [SerializeField]
        private DefenseStatIcons _statIcons = new DefenseStatIcons();

        [SerializeField]
        [Tooltip("Legacy \"HOW TO UNLOCK\" bubble. Cards no longer open it (every card opens the review popup, which " +
                 "shows the lock / event status itself); kept only so Back can still close it if something shows it.")]
        private TowerUnlockTooltipView _unlockTooltip;

        [SerializeField]
        [Tooltip("Card look (colours, icons, timings). Also referenced by every card.")]
        private TowerCardVisualConfig _cardConfig;

        private readonly List<DefenseEntry> _entries = new List<DefenseEntry>();
        private readonly Dictionary<TowerDefinition, GameObject> _previewModels = new Dictionary<TowerDefinition, GameObject>();
        private UiViewPool<TowerCardView> _cardPool;
        private UiViewPool<UpgradeCardView> _upgradeCardPool;

        private ApplicationServices _services;
        private TowerUnlockService _unlockService;
        private TowerMetaUpgradeService _upgradeService;
        private BaseDefenseUpgradeService _baseService;
        private DefenseMetaConfig _config;
        private int _selected = -1;
        private readonly List<TowerCardData> _cardData = new List<TowerCardData>();
        private readonly List<TowerCardView> _cardViews = new List<TowerCardView>();
        private TowerCardView _selectedCard;
        private Tween _openDelay;
        private bool _isInitialized;

        public void ReceiveApplicationServices(ApplicationServices services)
        {
            _services = services;
            if (services?.PlayerProfileService == null || services.TowerCatalog == null || _view == null)
            {
                Debug.LogError("[DefenseScreenPresenter] Missing profile, TowerCatalog or view; Defense tab left empty.", this);
                return;
            }

            _config = services.TowerCatalog.DefenseConfig;
            _unlockService = new TowerUnlockService(services.PlayerProfileService);
            _upgradeService = new TowerMetaUpgradeService(services.PlayerProfileService, _config);
            _baseService = new BaseDefenseUpgradeService(services.PlayerProfileService, _config);

            if (!_isInitialized)
            {
                _cardPool = new UiViewPool<TowerCardView>(_view.TowerCardTemplate, _view.TowerGrid);
                _upgradeCardPool = new UiViewPool<UpgradeCardView>(_view.UpgradeCardTemplate, _view.UpgradeCardGrid);
                WireView();
                _isInitialized = true;
            }

            Refresh();
        }

        private void WireView()
        {
            if (_view.GetCardsButton != null)
            {
                _view.GetCardsButton.onClick.AddListener(HandleGetCards);
            }

            if (_view.CritInfoButton != null)
            {
                _view.CritInfoButton.onClick.AddListener(HandleCritInfo);
            }

            if (_view.CritTooltipDismiss != null)
            {
                _view.CritTooltipDismiss.onClick.AddListener(HideCritInfo);
            }

            if (_popup != null)
            {
                _popup.CloseRequested += HandlePopupClose;
                _popup.PreviousRequested += HandlePrevious;
                _popup.NextRequested += HandleNext;
                _popup.LevelUpRequested += HandleLevelUp;
                _popup.StatusActionRequested += HandleStatusAction;
                _popup.HideImmediate();
            }

            HideCritInfo();
        }

        /// <summary>Re-reads everything and redraws the page (and the popup, if it is open).</summary>
        public void Refresh()
        {
            if (!_isInitialized)
            {
                return;
            }

            BuildEntries();
            RefreshCritPanel();
            RefreshTowerGrid();
            RefreshUpgradeCards();

            if (_popup != null && _popup.IsOpen && _selected >= 0 && _selected < _entries.Count)
            {
                _popup.Bind(_entries[_selected]);
            }
        }

        // ------------------------------------------------------------------ data

        private float CurrentCritDamage => _config != null ? _config.GetCritDamage(_upgradeService.GetTotalUpgradeLevels(_services.TowerCatalog)) : 1f;

        private void BuildEntries()
        {
            _entries.Clear();
            int coins = _services.PlayerProfileService.MetaCurrency;
            float critDamage = CurrentCritDamage;

            if (_config != null)
            {
                var entry = new DefenseEntry
                {
                    Id = "ufo_base",
                    Title = _config.BaseDisplayName,
                    Icon = _config.BaseIcon,
                    TypeIcon = _config.BaseTypeIcon,
                    IsBase = true,
                    IsUnlocked = true,
                    LevelIndex = _baseService.CurrentLevelIndex,
                    IsMaxLevel = _baseService.IsMaxLevel,
                    OwnedCoins = coins,
                    OwnedCards = _baseService.OwnedCards,
                    CardIcon = CardIcon(_config.BaseCardItemId),
                    UpgradeCheck = _baseService.CheckUpgrade(),
                    About = _config.BaseDescription,
                    PreviewModel = _config.BasePreviewModel,
                    Preview = _config.BasePreview,
                };
                _baseService.TryGetNextLevelCost(out entry.RequiredCoins, out entry.RequiredCards);
                DefenseStatBuilder.BuildBase(entry, _baseService, _config, ReferenceBaseHealth(), _statIcons);
                _entries.Add(entry);
            }

            TowerCatalog catalog = _services.TowerCatalog;
            for (int i = 0; i < catalog.Count; i++)
            {
                AddTowerEntry(catalog.GetTower(i), false, coins, critDamage);
            }

            // TEMPORARY test unlock: the towers behind the announced cards become owned towers of the collection.
            _testTowers.Clear();
            _config?.CollectTestUnlockedTowers(_testTowers);
            for (int i = 0; i < _testTowers.Count; i++)
            {
                AddTowerEntry(_testTowers[i], true, coins, critDamage);
            }

            BuildAnnouncedEntries();
        }

        private readonly List<TowerDefinition> _testTowers = new List<TowerDefinition>();

        /// <summary>The element colour of the Tower Collection card, for the 3D showcase's rim light.</summary>
        private Color AccentOf(TowerElement element)
        {
            return _cardConfig != null ? _cardConfig.GetElement(element).Color : new Color(0f, 0f, 0f, 0f);
        }

        private void AddTowerEntry(TowerDefinition tower, bool forceUnlocked, int coins, float critDamage)
        {
            {
                if (tower == null)
                {
                    return;
                }

                bool unlocked = forceUnlocked || _unlockService.IsUnlocked(tower);
                int level = _upgradeService.GetCurrentLevelIndex(tower);
                var entry = new DefenseEntry
                {
                    Id = tower.Id,
                    Title = tower.DisplayName,
                    Icon = tower.StatsIcon,
                    TypeIcon = tower.StatsTypeIcon,
                    Tower = tower,
                    IsUnlocked = unlocked,
                    UnlockCost = tower.UnlockCost,
                    LevelIndex = level,
                    IsMaxLevel = unlocked && _upgradeService.IsMaxLevel(tower),
                    OwnedCoins = coins,
                    OwnedCards = _upgradeService.GetOwnedCards(tower),
                    CardIcon = CardIcon(tower.UpgradeCardItemId),
                    UpgradeCheck = _upgradeService.CheckUpgrade(tower),
                    UpgradeBonus = _config != null ? level * _config.CritDamagePerUpgradeLevel : 0f,
                    About = tower.Description,
                    PreviewModel = tower.PreviewPrefab != null ? tower.PreviewPrefab : PreviewModelOf(tower),
                    Preview = tower.Preview,
                    PreviewAccent = AccentOf(tower.Element),
                    UnlockSource = TowerUnlockSource.Coins,
                };

                if (unlocked)
                {
                    _upgradeService.TryGetNextLevelCost(tower, out entry.RequiredCoins, out entry.RequiredCards);
                }
                else
                {
                    entry.RequiredCoins = tower.UnlockCost;
                    entry.Status = DefenseEntryStatus.LockedCoins;
                    entry.StatusTitle = DefenseStrings.HowToUnlock;
                    entry.StatusRequirement = string.Format(CultureInfo.InvariantCulture, DefenseStrings.UnlockWithCoins, CurrencyFormatter.Format(tower.UnlockCost));
                    entry.StatusBanner = entry.StatusRequirement;
                    entry.StatusDetail = DefenseStrings.UnlockWithCoinsDetail;
                    entry.StatusAccent = new Color(1f, 0.82f, 0.32f);
                }

                DefenseStatBuilder.BuildTower(entry, tower, level, _config, critDamage, _statIcons);
                _entries.Add(entry);
            }
        }

        /// <summary>The announced towers (event / Engineer House / research / campaign / boss) as review entries, in
        /// card order after the real towers. They open the same popup with their 3D model and stats; the status strip
        /// and panel say how to get them. Nothing here can be bought or upgraded.</summary>
        private void BuildAnnouncedEntries()
        {
            int announced = _config != null ? _config.ComingSoonCardCount : 0;
            for (int i = 0; i < announced; i++)
            {
                DefenseMetaConfig.ComingSoonCard soon = _config.GetComingSoonCard(i);
                if (soon.Tower != null && _testTowers.Contains(soon.Tower))
                {
                    continue; // test-unlocked: already listed as an owned tower
                }

                bool isEvent = soon.IsEvent || soon.UnlockSource == TowerUnlockSource.Event;
                TowerUnlockSource source = isEvent ? TowerUnlockSource.Event : soon.UnlockSource;
                var entry = new DefenseEntry
                {
                    Id = "announced_" + i,
                    Title = string.IsNullOrEmpty(soon.DisplayName) ? FirstLine(soon.Label) : soon.DisplayName,
                    Icon = soon.Icon,
                    TypeIcon = soon.TypeIcon,
                    IsAnnounced = true,
                    AnnouncedIndex = i,
                    UnlockSource = source,
                    About = string.IsNullOrEmpty(soon.Description) ? DefenseStrings.AboutFallback : soon.Description,
                    PreviewModel = soon.PreviewPrefab,
                    Preview = soon.Preview,
                    PreviewAccent = AccentOf(soon.Element),
                };

                TowerCardVisualConfig.UnlockSourceLook look = _cardConfig != null ? _cardConfig.GetUnlockSource(source) : default;
                string howToGet;
                if (isEvent)
                {
                    string eventName = string.IsNullOrEmpty(soon.RequirementTitle) ? "the event" : Capitalize(soon.RequirementTitle);
                    howToGet = string.Format(CultureInfo.InvariantCulture, DefenseStrings.EventShort, eventName);
                    entry.StatusTitle = DefenseStrings.EventStatus;
                    entry.StatusRequirement = string.Format(CultureInfo.InvariantCulture, DefenseStrings.AvailableDuring, eventName);
                    entry.StatusAccent = _cardConfig != null ? Color.Lerp(_cardConfig.Event.Glow, Color.white, 0.25f) : new Color(1f, 0.45f, 0.78f);
                    entry.StatusAction = DefenseStrings.GoToRewards;
                    entry.StatusActionEnabled = false; // the game has no event rewards screen yet; never a dead link
                    switch (soon.EventState)
                    {
                        case TowerEventState.ComingSoon:
                            entry.Status = DefenseEntryStatus.EventComingSoon;
                            entry.StatusBanner = DefenseStrings.EventComingSoon;
                            entry.StatusDetail = DefenseStrings.EventDetailInactive;
                            break;
                        case TowerEventState.Ended:
                            entry.Status = DefenseEntryStatus.EventEnded;
                            entry.StatusBanner = DefenseStrings.EventEnded;
                            entry.StatusDetail = DefenseStrings.EventDetailEnded;
                            break;
                        default:
                            // "Active" in the card data, but the game has no live event system yet: not available.
                            entry.Status = DefenseEntryStatus.EventActive;
                            entry.StatusBanner = DefenseStrings.EventNotAvailable;
                            entry.StatusDetail = DefenseStrings.EventDetailInactive;
                            break;
                    }
                }
                else
                {
                    string howTo = string.IsNullOrEmpty(look.HowTo) ? "{0} {1}" : look.HowTo;
                    entry.Status = DefenseEntryStatus.LockedSource;
                    entry.StatusTitle = DefenseStrings.HowToUnlock;
                    entry.StatusRequirement = string.Format(CultureInfo.InvariantCulture, howTo, Capitalize(soon.RequirementTitle), Capitalize(soon.RequirementValue)).Trim();
                    entry.StatusBanner = string.Format(CultureInfo.InvariantCulture, DefenseStrings.UnlockBanner, entry.StatusRequirement);
                    howToGet = entry.StatusRequirement;
                    entry.StatusDetail = DefenseStrings.NotUpgradableLocked;
                    entry.StatusAccent = new Color(0.45f, 0.9f, 1f);
                    entry.StatusAction = DestinationLabel(source);
                    entry.StatusActionEnabled = entry.StatusAction != null && _menuShell != null && TabFor(source).HasValue;
                }

                DefenseStatBuilder.BuildAnnounced(entry, soon, howToGet, look.Icon, _statIcons);
                _entries.Add(entry);
            }
        }

        private static string DestinationLabel(TowerUnlockSource source)
        {
            switch (source)
            {
                case TowerUnlockSource.EngineerHouse: return DefenseStrings.GoToEngineer;
                case TowerUnlockSource.Research: return DefenseStrings.GoToResearch;
                case TowerUnlockSource.Campaign:
                case TowerUnlockSource.Boss: return DefenseStrings.GoToCampaign;
                default: return null;
            }
        }

        /// <summary>The purely visual branch of a tower prefab (its "Model..." child: meshes only), so the showcase
        /// never clones targeting, attack or build logic. Cached per tower; falls back to the first child that has
        /// mesh renderers.</summary>
        private GameObject PreviewModelOf(TowerDefinition tower)
        {
            if (tower == null || tower.Prefab == null)
            {
                return null;
            }

            if (_previewModels.TryGetValue(tower, out GameObject cached))
            {
                return cached;
            }

            // The tower's Phase 1 model (TowerDefinition is the source of truth for the in-level looks).
            GameObject found = tower.GetPhaseModel(1);
            Transform root = tower.Prefab.transform;
            for (int i = 0; i < root.childCount && found == null; i++)
            {
                Transform child = root.GetChild(i);
                if (child.name.StartsWith("Model", System.StringComparison.Ordinal) && child.GetComponentInChildren<MeshRenderer>(true) != null)
                {
                    found = child.gameObject;
                }
            }

            for (int i = 0; i < root.childCount && found == null; i++)
            {
                Transform child = root.GetChild(i);
                if (child.gameObject.activeSelf && child.GetComponent<ParticleSystem>() == null && child.GetComponentInChildren<MeshRenderer>(false) != null)
                {
                    found = child.gameObject;
                }
            }

            _previewModels[tower] = found;
            return found;
        }

        private int CurrentForce()
        {
            return PlayerPowerCalculator.Compute(_services.PlayerProfileService, _services.TowerCatalog, _services.BaseProgression, _services.Inventory);
        }

        /// <summary>Base health the UFO Base card quotes: the first level's BaseMaxHealth (every level's value scales
        /// by the same factor).</summary>
        private int ReferenceBaseHealth()
        {
            LevelCatalog levels = _services.LevelCatalog;
            if (levels != null)
            {
                for (int i = 0; i < levels.Count; i++)
                {
                    LevelCatalogEntry level = levels.GetEntry(i);
                    if (level != null && level.LevelDefinition != null)
                    {
                        return level.LevelDefinition.BaseMaxHealth;
                    }
                }
            }

            return 100;
        }

        private Sprite CardIcon(string itemId)
        {
            return _services.Inventory != null && _services.Inventory.TryGetDefinition(itemId, out MetaItemDefinition item) ? item.Icon : null;
        }

        // ------------------------------------------------------------------ page

        private void RefreshCritPanel()
        {
            if (_view.CritPanel != null)
            {
                _view.CritPanel.SetActive(_config != null);
            }

            if (_view.CritValue != null && _config != null)
            {
                _view.CritValue.text = DefenseStatBuilder.Percent(CurrentCritDamage);
            }
        }

        private void RefreshTowerGrid()
        {
            BuildCardData();
            string selectedId = _selectedCard != null && _selectedCard.Data != null ? _selectedCard.Data.TowerId : null;
            _selectedCard = null;
            _cardViews.Clear();

            _cardPool.Begin();
            for (int i = 0; i < _cardData.Count; i++)
            {
                TowerCardView card = _cardPool.Take();
                if (card == null)
                {
                    continue;
                }

                card.Clicked -= HandleCardClicked;
                card.Clicked += HandleCardClicked;
                card.Bind(_cardData[i]);
                _cardViews.Add(card);
                if (selectedId != null && _cardData[i].TowerId == selectedId && _popup != null && _popup.IsOpen)
                {
                    card.SetSelected(true, false);
                    _selectedCard = card;
                }
            }

            _cardPool.End();
        }

        /// <summary>One card per entry, in entry order: the UFO Base, the catalog towers, then the announced towers
        /// from DefenseMetaConfig (event / Engineer House...). Every card points at its entry, so every card opens
        /// the review popup.</summary>
        private void BuildCardData()
        {
            _cardData.Clear();
            for (int i = 0; i < _entries.Count; i++)
            {
                DefenseEntry entry = _entries[i];
                if (entry.IsAnnounced)
                {
                    _cardData.Add(AnnouncedCardData(entry, i));
                    continue;
                }

                TowerDefinition tower = entry.Tower;
                _cardData.Add(new TowerCardData
                {
                    TowerId = entry.Id,
                    DisplayName = entry.IsBase ? entry.Title : ShortName(entry.Title),
                    Picture = entry.Icon,
                    ElementIcon = entry.TypeIcon,
                    Rarity = entry.IsBase ? (_config != null ? _config.BaseRarity : TowerRarity.Legendary) : tower != null ? tower.Rarity : TowerRarity.Common,
                    Element = tower != null ? tower.Element : TowerElement.Physical,
                    State = entry.IsUnlocked ? TowerCardState.Unlocked : TowerCardState.Locked,
                    IsBase = entry.IsBase,
                    Level = entry.LevelIndex + 1,
                    IsMaxLevel = entry.IsMaxLevel,
                    IsNew = !entry.IsBase && entry.IsUnlocked && _services.PlayerProfileService.IsTowerNew(entry.Id),
                    CanUpgrade = entry.IsUnlocked && entry.UpgradeCheck == MetaUpgradeResult.Success,
                    UnlockSource = TowerUnlockSource.Coins,
                    RequirementTitle = DefenseStrings.Unlock,
                    RequirementValue = CurrencyFormatter.Format(entry.UnlockCost),
                    EntryIndex = i,
                });
            }
        }

        private TowerCardData AnnouncedCardData(DefenseEntry entry, int entryIndex)
        {
            DefenseMetaConfig.ComingSoonCard soon = _config.GetComingSoonCard(entry.AnnouncedIndex);
            bool isEvent = entry.UnlockSource == TowerUnlockSource.Event;
            TowerCardState state = !isEvent ? TowerCardState.Locked
                : soon.EventState == TowerEventState.ComingSoon ? TowerCardState.ComingSoon
                : soon.EventState == TowerEventState.Ended ? TowerCardState.EventExpired
                : TowerCardState.EventActive;
            return new TowerCardData
            {
                TowerId = entry.Id,
                DisplayName = soon.DisplayName,
                Picture = soon.Icon,
                ElementIcon = soon.TypeIcon,
                Rarity = soon.Rarity,
                Element = soon.Element,
                State = state,
                UnlockSource = entry.UnlockSource,
                RequirementTitle = string.IsNullOrEmpty(soon.RequirementTitle) ? FirstLine(soon.Label) : soon.RequirementTitle,
                RequirementValue = soon.RequirementValue,
                EntryIndex = entryIndex,
            };
        }

        /// <summary>"Blaster Tower" -> "Blaster": the card strip is narrow and every card is a tower.</summary>
        private static string ShortName(string title)
        {
            if (string.IsNullOrEmpty(title))
            {
                return string.Empty;
            }

            const string suffix = " Tower";
            return title.EndsWith(suffix, System.StringComparison.OrdinalIgnoreCase) ? title.Substring(0, title.Length - suffix.Length) : title;
        }

        private static string FirstLine(string label)
        {
            if (string.IsNullOrEmpty(label))
            {
                return string.Empty;
            }

            int newline = label.IndexOf('\n');
            return newline >= 0 ? label.Substring(0, newline) : label;
        }

        private void RefreshUpgradeCards()
        {
            _upgradeCardPool.Begin();
            int shown = 0;
            if (_services.Inventory != null)
            {
                // Owned cards only (zero-count cards stay hidden, as before), in Tower Collection order; cards of no
                // collection entry come last. Every tower has its own card, so the art says which tower it upgrades.
                List<MaterialEntry> materials = _services.Inventory.GetMaterials();
                materials.Sort((a, b) =>
                {
                    int order = EntryIndexOfCard(a.Definition).CompareTo(EntryIndexOfCard(b.Definition));
                    return order != 0 ? order : b.Amount.CompareTo(a.Amount);
                });
                for (int i = 0; i < materials.Count; i++)
                {
                    MaterialEntry material = materials[i];
                    if (material.Amount <= 0 || !IsUpgradeCard(material.Definition))
                    {
                        continue;
                    }

                    UpgradeCardView card = _upgradeCardPool.Take();
                    if (card != null)
                    {
                        int entry = EntryIndexOfCard(material.Definition);
                        card.Configure(material.Definition.Icon, material.Amount,
                            entry < _entries.Count ? () => OpenPopup(entry) : (System.Action)null);
                        shown++;
                    }
                }
            }

            _upgradeCardPool.End();
            if (_view.NoCardsLabel != null)
            {
                _view.NoCardsLabel.SetActive(shown == 0);
            }
        }

        /// <summary>The Defense entry (tower or Base) this card levels up; _entries.Count when none does.</summary>
        private int EntryIndexOfCard(MetaItemDefinition item)
        {
            if (item == null || string.IsNullOrEmpty(item.Id))
            {
                return _entries.Count;
            }

            for (int i = 0; i < _entries.Count; i++)
            {
                DefenseEntry entry = _entries[i];
                bool match = entry.Tower != null
                    ? entry.Tower.UpgradeCardItemId == item.Id
                    : entry.IsBase && _config != null && _config.BaseCardItemId == item.Id;
                if (match)
                {
                    return i;
                }
            }

            return _entries.Count;
        }

        /// <summary>An upgrade card is an item some Defense entry levels up with, or any other "card_" material
        /// (cards of towers that are not in the game yet still show in the collection's inventory).</summary>
        private bool IsUpgradeCard(MetaItemDefinition item)
        {
            if (item == null || string.IsNullOrEmpty(item.Id))
            {
                return false;
            }

            if (item.Id.StartsWith("card_", System.StringComparison.Ordinal))
            {
                return true;
            }

            if (_config != null && item.Id == _config.BaseCardItemId)
            {
                return true;
            }

            for (int i = 0; i < _entries.Count; i++)
            {
                if (_entries[i].Tower != null && _entries[i].Tower.UpgradeCardItemId == item.Id)
                {
                    return true;
                }
            }

            return false;
        }

        // ------------------------------------------------------------------ interaction

        private void HandleCardClicked(TowerCardView card, TowerCardData data)
        {
            if (card == null || data == null)
            {
                return;
            }

            // Every card - owned, locked, event (live / coming soon / ended), Engineer House, research, campaign, boss
            // and the Base - opens the same 3D review. Lock and event state are shown inside the review, never as a
            // gate in front of it.
            HideCritInfo();
            OpenEntry(card, data);
        }

        /// <summary>Selects the card (pop + glow), clears NEW, then opens the review popup after a short beat.</summary>
        private void OpenEntry(TowerCardView card, TowerCardData data)
        {
            if (_popup == null || data.EntryIndex < 0 || data.EntryIndex >= _entries.Count)
            {
                Debug.LogWarning("[Defense] Card " + data.TowerId + " has no review entry.", this);
                return;
            }

            SelectCard(card);
            if (data.IsNew)
            {
                card.ClearNew();
                _services.PlayerProfileService.ClearTowerNew(data.TowerId);
            }

            int index = data.EntryIndex;
            _openDelay?.Kill();
            float delay = _cardConfig != null ? _cardConfig.OpenDelay : 0.12f;
            _openDelay = DOVirtual.DelayedCall(delay, () => OpenPopup(index), true).SetLink(gameObject);
        }

        private void OpenPopup(int index)
        {
            if (_popup == null || index < 0 || index >= _entries.Count)
            {
                return;
            }

            _selected = index;
            _popup.Open(_entries[index], _entries.Count > 1);
            Log("Selected: " + _entries[index].Id);
        }

        /// <summary>The status panel's button: an announced tower's "Go to ..." closes the review and opens the tab
        /// where it is earned. Event towers have no destination yet (the button is shown disabled).</summary>
        private void HandleStatusAction()
        {
            if (_selected < 0 || _selected >= _entries.Count)
            {
                return;
            }

            DefenseEntry entry = _entries[_selected];
            MenuTab? tab = entry.StatusActionEnabled ? TabFor(entry.UnlockSource) : null;
            if (!tab.HasValue || _menuShell == null)
            {
                return;
            }

            HandlePopupClose();
            _menuShell.SwitchTab(tab.Value);
        }

        private static MenuTab? TabFor(TowerUnlockSource source)
        {
            switch (source)
            {
                case TowerUnlockSource.EngineerHouse:
                case TowerUnlockSource.Research:
                    return MenuTab.Base;
                case TowerUnlockSource.Campaign:
                case TowerUnlockSource.Boss:
                    return MenuTab.Play;
                default:
                    return null;
            }
        }

        private static string Capitalize(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            string lower = text.ToLowerInvariant();
            var builder = new System.Text.StringBuilder(lower.Length);
            bool start = true;
            for (int i = 0; i < lower.Length; i++)
            {
                char c = lower[i];
                builder.Append(start ? char.ToUpperInvariant(c) : c);
                start = c == ' ' || c == '\n';
            }

            return builder.ToString();
        }

        private void SelectCard(TowerCardView card)
        {
            if (_selectedCard == card)
            {
                return;
            }

            if (_selectedCard != null)
            {
                _selectedCard.SetSelected(false);
            }

            _selectedCard = card;
            if (card != null)
            {
                card.SetSelected(true);
            }
        }

        /// <summary>Keeps the highlighted card in step with the popup's previous / next.</summary>
        private void SelectCardForEntry(int entryIndex)
        {
            for (int i = 0; i < _cardViews.Count; i++)
            {
                TowerCardView view = _cardViews[i];
                if (view != null && view.Data != null && view.Data.EntryIndex == entryIndex)
                {
                    SelectCard(view);
                    return;
                }
            }
        }

        /// <summary>Android back on the Defense tab: closes the unlock tooltip, then the detail popup.</summary>
        public bool TryHandleBack()
        {
            if (_unlockTooltip != null && _unlockTooltip.IsOpen)
            {
                _unlockTooltip.Close();
                return true;
            }

            if (_popup != null && _popup.IsOpen)
            {
                HandlePopupClose();
                return true;
            }

            return false;
        }

        private void HandlePopupClose()
        {
            _popup.Close();
            SelectCard(null);
        }

        private void HandlePrevious()
        {
            Step(-1);
        }

        private void HandleNext()
        {
            Step(1);
        }

        private void Step(int direction)
        {
            if (_entries.Count == 0)
            {
                return;
            }

            _selected = (_selected + direction + _entries.Count) % _entries.Count;
            _popup.SwitchTo(_entries[_selected], direction);
            SelectCardForEntry(_selected);
        }

        private void HandleLevelUp()
        {
            if (_selected < 0 || _selected >= _entries.Count)
            {
                return;
            }

            DefenseEntry entry = _entries[_selected];
            if (!entry.CanProgress)
            {
                return; // announced towers are view-only
            }

            int forceBefore = CurrentForce();
            MetaUpgradeResult result;
            if (entry.IsBase)
            {
                result = _baseService.TryUpgrade();
            }
            else if (!entry.IsUnlocked)
            {
                result = _unlockService.TryUnlock(entry.Tower) ? MetaUpgradeResult.Success : MetaUpgradeResult.InsufficientCoins;
            }
            else
            {
                result = _upgradeService.TryUpgradeWithResult(entry.Tower);
            }

            if (result != MetaUpgradeResult.Success)
            {
                Log("Upgrade failed: " + result + " (" + entry.Id + ")");
                if (result == MetaUpgradeResult.InsufficientCoins)
                {
                    _popup.ShowToast(DefenseStrings.NotEnoughCoins);
                }
                else if (result == MetaUpgradeResult.InsufficientCards)
                {
                    _popup.ShowToast(DefenseStrings.NotEnoughCards);
                }

                return;
            }

            Log("Upgrade success: " + entry.Id);
            Refresh();                               // cards, crit line, inventory and the open popup, in place
            _popup.PlayUpgradeFeedback();
            _popup.PlayForceGain(forceBefore, CurrentForce()); // the existing Power total; silent when it did not change
            _menuShell?.RefreshHud();                // coins and power in the top bar
            _services.Inventory?.NotifyChanged();    // the Inventory tab's material grid
        }

        private void HandleGetCards()
        {
            // Cards come from the shop's exchange and from level rewards; there is no free / ad claim in the game.
            _menuShell?.SwitchTab(MenuTab.Shop);
        }

        private void HandleCritInfo()
        {
            if (_config == null || _view.CritTooltip == null)
            {
                return;
            }

            if (_view.CritTooltipText != null)
            {
                _view.CritTooltipText.text = string.Format(CultureInfo.InvariantCulture, DefenseStrings.CritInfo,
                    DefenseStatBuilder.Percent(_config.CritChance), DefenseStatBuilder.Percent(CurrentCritDamage),
                    DefenseStatBuilder.Percent(_config.BaseCritDamage), DefenseStatBuilder.Percent(_config.CritDamagePerUpgradeLevel));
            }

            _view.CritTooltip.SetActive(true);
        }

        private void HideCritInfo()
        {
            if (_view != null && _view.CritTooltip != null)
            {
                _view.CritTooltip.SetActive(false);
            }
        }

        private void OnDisable()
        {
            _openDelay?.Kill();
            if (_unlockTooltip != null)
            {
                _unlockTooltip.Close();
            }

            SelectCard(null);
            if (_popup != null && _popup.IsOpen)
            {
                _popup.HideImmediate();
            }
        }

        [System.Diagnostics.Conditional("UNITY_EDITOR"), System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
        private static void Log(string message)
        {
            Debug.Log("[Defense] " + message);
        }

        private void OnDestroy()
        {
            if (_popup != null)
            {
                _popup.CloseRequested -= HandlePopupClose;
                _popup.PreviousRequested -= HandlePrevious;
                _popup.NextRequested -= HandleNext;
                _popup.LevelUpRequested -= HandleLevelUp;
                _popup.StatusActionRequested -= HandleStatusAction;
            }
        }
    }
}
