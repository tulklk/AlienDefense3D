using UnityEngine;

namespace AlienDefense.Meta.Saucers
{
    /// <summary>Saucer rarity. Serialized by number - append only. Rarity is presentation only: it never grants combat
    /// bonuses by itself.</summary>
    public enum SaucerRarity
    {
        Common = 0,
        Rare = 1,
        Epic = 2,
        Legendary = 3,
        Mythic = 4,
    }

    /// <summary>How a saucer is obtained. Only <see cref="Default"/> is active today: every other route needs an
    /// approved economy value (see Docs/Saucers/SAUCER_CATALOG.md) before <see cref="SaucerDefinition.AcquisitionApproved"/>
    /// may be switched on.</summary>
    public enum SaucerAcquisition
    {
        Default = 0,
        Coins = 1,
        Gems = 2,
        Fragments = 3,
        Event = 4,
        Achievement = 5,
    }

    /// <summary>One saucer of the Galactic Saucer Collection (visual identity of the player's UFO). Visual only: the
    /// gameplay UFO (UFO_Player) keeps its movement, collider, beam and stats whatever saucer is equipped.
    ///
    /// The hull prefab is authored in UFO model units (the UFO_Player "ufo" model root: hull radius ~0.34, cockpit
    /// collar at y -0.128, radius 0.14) so the shared glass cockpit and the AlienDrive pilot fit every saucer.</summary>
    [CreateAssetMenu(fileName = "Saucer_", menuName = "AlienDefense/Meta/Saucer")]
    public sealed class SaucerDefinition : ScriptableObject
    {
        [SerializeField] private string _id;
        [SerializeField] private string _displayName;
        [SerializeField, TextArea(2, 4)] private string _description;
        [SerializeField] private SaucerRarity _rarity;
        [SerializeField, Min(0)] private int _sortOrder;
        [SerializeField] private Sprite _icon;

        [Header("Visual")]
        [SerializeField, Tooltip("Hull assembly (model units). Empty = the original UFO hull (the default saucer).")]
        private GameObject _hullPrefab;
        [SerializeField, Tooltip("On: the hull prefab is an upgrade overlay on the original UFO hull (the default saucer).")]
        private bool _keepBaseHull;
        [SerializeField, Tooltip("Cockpit glass material for this saucer (tint). Empty = the shared default glass.")]
        private Material _glassMaterial;
        [SerializeField, Tooltip("Canopy scale (x, y, z) - the glass, its mount ring and light strip.")]
        private Vector3 _canopyScale = Vector3.one;
        [SerializeField, Tooltip("Directional designs (racer, pumpkin face...) do not take the idle hull spin.")]
        private bool _stabilizeHull;
        [SerializeField] private Color _themeColor = Color.cyan;

        [Header("Saucer Card collection")]
        [SerializeField, Tooltip("This saucer's own card (a MetaItem in the shared inventory).")]
        private MetaItemDefinition _cardItem;
        [SerializeField, Tooltip("Card artwork rendered from the model with its themed background (grid, popups, item icon).")]
        private Sprite _cardArt;
        [SerializeField, Tooltip("Exactly three: 1 star (Signature), 3 stars (Advanced), 5 stars (Ultimate). Concepts until approved.")]
        private SaucerAbility[] _abilities = System.Array.Empty<SaucerAbility>();

        [Header("Tractor beam look (visual only)")]
        [SerializeField] private SaucerBeamProfile _beam = new SaucerBeamProfile();

        [Header("Movement joystick look (visual only)")]
        [SerializeField] private SaucerJoystickSkin _joystick = new SaucerJoystickSkin();

        [Header("Specialization (design direction - NOT an active perk)")]
        [SerializeField] private string _specialization;

        [Header("Acquisition (PROPOSED until approved)")]
        [SerializeField] private SaucerAcquisition _acquisition;
        [SerializeField, Min(0), Tooltip("Proposed price / fragments. Ignored while AcquisitionApproved is off.")]
        private int _proposedAmount;
        [SerializeField, Tooltip("Off = the unlock button only explains the requirement; no resource is ever spent.")]
        private bool _acquisitionApproved;

        public string Id => _id;
        public string DisplayName => string.IsNullOrEmpty(_displayName) ? _id : _displayName;
        public string Description => _description;
        public SaucerRarity Rarity => _rarity;
        public int SortOrder => _sortOrder;
        public Sprite Icon => _icon;
        public GameObject HullPrefab => _hullPrefab;
        public Material GlassMaterial => _glassMaterial;
        public bool KeepBaseHull => _keepBaseHull;
        public MetaItemDefinition CardItem => _cardItem;
        public string CardItemId => _cardItem != null ? _cardItem.Id : string.Empty;
        public Sprite CardArt => _cardArt != null ? _cardArt : _icon;
        public SaucerBeamProfile Beam => _beam;
        public SaucerJoystickSkin Joystick => _joystick;
        public System.Collections.Generic.IReadOnlyList<SaucerAbility> Abilities => _abilities ?? System.Array.Empty<SaucerAbility>();
        public Vector3 CanopyScale => _canopyScale;
        public bool StabilizeHull => _stabilizeHull;
        public Color ThemeColor => _themeColor;
        public string Specialization => _specialization;
        public SaucerAcquisition Acquisition => _acquisition;
        public int ProposedAmount => _proposedAmount;
        public bool AcquisitionApproved => _acquisitionApproved && _acquisition != SaucerAcquisition.Default;
        public bool IsDefault => _acquisition == SaucerAcquisition.Default;

        public static string RarityLabel(SaucerRarity rarity)
        {
            switch (rarity)
            {
                case SaucerRarity.Rare: return "RARE";
                case SaucerRarity.Epic: return "EPIC";
                case SaucerRarity.Legendary: return "LEGENDARY";
                case SaucerRarity.Mythic: return "MYTHIC";
                default: return "COMMON";
            }
        }

        public static Color RarityColor(SaucerRarity rarity)
        {
            switch (rarity)
            {
                case SaucerRarity.Rare: return new Color(0.2f, 0.72f, 1f);
                case SaucerRarity.Epic: return new Color(0.68f, 0.36f, 1f);
                case SaucerRarity.Legendary: return new Color(1f, 0.74f, 0.18f);
                case SaucerRarity.Mythic: return new Color(1f, 0.28f, 0.55f);
                default: return new Color(0.78f, 0.82f, 0.88f);
            }
        }

#if UNITY_EDITOR
        public void EditorSetup(string id, string displayName, string description, SaucerRarity rarity, int sortOrder, Sprite icon,
            GameObject hullPrefab, Material glass, Vector3 canopyScale, bool stabilizeHull, Color themeColor, string specialization,
            SaucerAcquisition acquisition, int proposedAmount)
        {
            _id = id;
            _displayName = displayName;
            _description = description;
            _rarity = rarity;
            _sortOrder = sortOrder;
            _icon = icon;
            _hullPrefab = hullPrefab;
            _keepBaseHull = acquisition == SaucerAcquisition.Default;
            _glassMaterial = glass;
            _canopyScale = canopyScale;
            _stabilizeHull = stabilizeHull;
            _themeColor = themeColor;
            _specialization = specialization;
            _acquisition = acquisition;
            _proposedAmount = proposedAmount;
            _acquisitionApproved = false; // never switched on by a builder: needs an approved economy value
        }

        public void EditorSetIcon(Sprite icon) => _icon = icon;
        public void EditorSetBeam(SaucerBeamProfile beam) => _beam = beam ?? new SaucerBeamProfile();
        public void EditorSetJoystick(SaucerJoystickSkin skin) => _joystick = skin ?? new SaucerJoystickSkin();

        public void EditorSetProgression(MetaItemDefinition cardItem, Sprite cardArt, SaucerAbility[] abilities)
        {
            _cardItem = cardItem;
            _cardArt = cardArt;
            _abilities = abilities ?? System.Array.Empty<SaucerAbility>();
        }
#endif
    }
}
