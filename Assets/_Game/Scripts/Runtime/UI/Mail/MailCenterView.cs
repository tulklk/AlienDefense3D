using System;
using AlienDefense.UI.MainMenu;
using AlienDefense.UI.Shop;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Mail
{
    /// <summary>Every object of the Galactic Mail screen (inbox, detail, dialogs). Built by MailCenterBuilder; the presenter
    /// fills it. No logic here.</summary>
    public sealed class MailCenterView : MonoBehaviour
    {
        [Header("Root")]
        public CanvasGroup RootGroup;
        public RectTransform Window;
        public TMP_Text UnreadCounter;
        public Button CloseButton;
        public Button RefreshButton;
        public TMP_Text StatusText;
        public GameObject StatusBar;

        [Header("Inbox")]
        public GameObject InboxPanel;
        public Button[] TabButtons = new Button[3];
        public Image[] TabImages = new Image[3];
        public TMP_Text[] TabLabels = new TMP_Text[3];
        public Sprite TabSelected;
        public Sprite TabNormal;
        public ScrollRect ListScroll;
        public RectTransform ListContent;
        public MailCardView CardTemplate;
        public GameObject EmptyState;
        public TMP_Text EmptyTitle;
        public TMP_Text EmptyBody;
        public UnityEngine.UI.Button ShowMoreButton;
        public Button BackButton;
        public Button DeleteAllReadButton;
        public Button ClaimAllButton;
        public TMP_Text ClaimAllLabel;
        [Tooltip("V3.2: 'Footer actions apply to the whole inbox.' - shown on the Unread / Rewards tabs. Optional.")]
        public TMP_Text InboxScopeNote;
        [Tooltip("V3.2: empty-inbox hologram (gentle float) and its cyan pedestal light. Optional.")]
        public RectTransform EmptyIcon;
        public RectTransform EmptyGlow;

        [Header("Detail")]
        public GameObject DetailPanel;
        public ScrollRect DetailScroll;
        public Image Banner;
        public TMP_Text BannerDate;
        public Image DetailIcon;
        public TMP_Text DetailSubject;
        public TMP_Text DetailSender;
        public TMP_Text Body;
        public GameObject RewardsSection;
        public RectTransform RewardGrid;
        public ShopRewardIconView RewardTemplate;
        public Button ClaimButton;
        public TMP_Text ClaimLabel;
        public Image ClaimImage;
        public Sprite ClaimSprite;
        public Sprite ClaimedSprite;
        public GameObject ExpiryRow;
        public TMP_Text ExpiryText;
        public Button ExpiryInfoButton;
        public Button PrevButton;
        public Button NextButton;
        [Tooltip("UI V2: '3 / 9' between Previous and Next (position inside the current filter). Optional.")]
        public TMP_Text NavPosition;

        [Header("Detail layout (V3.1, optional)")]
        [Tooltip("Scroll area of the detail; its bottom follows the sticky action area.")]
        public RectTransform DetailScrollArea;
        [Tooltip("Sticky area above the navigation row: expiry row (top) + Claim (bottom).")]
        public RectTransform ActionArea;
        public float DetailScrollBottom = 370f;
        public float ClaimAreaHeight = 150f;
        public float ExpiryAreaHeight = 60f;
        [Tooltip("Colour of the Contents panel: mail rich-text colours are darkened on screen until they read against it.")]
        public Color BodyPanelColor = new Color(0.62f, 0.84f, 0.98f, 1f);
        public Button DetailBackButton;
        public Button DeleteButton;

        [Header("Dialogs")]
        public GameObject ConfirmDialog;
        public TMP_Text ConfirmTitle;
        public TMP_Text ConfirmMessage;
        public Button ConfirmCancel;
        public Button ConfirmOk;
        public TMP_Text ConfirmOkLabel;
        public GameObject SummaryDialog;
        public TMP_Text SummaryTitle;
        public TMP_Text SummaryMessage;
        public RectTransform SummaryGrid;
        public Button SummaryOk;
        public GameObject Toast;
        public TMP_Text ToastText;

        [Header("Reward icons")]
        public Sprite CoinIcon;
        public Sprite GemIcon;
        public Sprite XpIcon;
        public Sprite EnergyIcon;
        public Sprite UnknownIcon;
    }
}
