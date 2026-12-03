using System;
using AlienDefense.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Social
{
    public enum FriendsTab
    {
        Friends,
        Add,
        Requests,
        Blocked,

        /// <summary>Social Phase 3: Friend Energy Gifts (SEND / RECEIVE).</summary>
        Gifts
    }

    /// <summary>FRIENDS CENTER popup (prefab FriendsCenterPanel, built by SocialUiBuilder). Dumb view: identity card, four tabs,
    /// per-tab tools, one virtualised list and one state area (loading / empty / error + retry).</summary>
    public sealed class FriendsCenterView : MonoBehaviour
    {
        [SerializeField] private MenuModal _modal;
        [SerializeField] private Button _close;
        [SerializeField] private Button _refresh;
        [SerializeField] private GameObject _refreshSpinner;
        [SerializeField] private Button _privacy;
        [SerializeField] private Image _statusDot;
        [SerializeField] private TMP_Text _statusText;

        [Header("Identity card")]
        [SerializeField] private Button _identity;
        [SerializeField] private Image _identityAvatar;
        [SerializeField] private TMP_Text _identityName;
        [SerializeField] private TMP_Text _identityTag;
        [SerializeField] private TMP_Text _identityCode;
        [Tooltip("Optional: the player's equipped cosmetic frame drawn over the identity portrait.")]
        [SerializeField] private Image _identityFrame;
        [Tooltip("Optional: the plain frame shown only while no cosmetic frame is known.")]
        [SerializeField] private Image _identityPlainFrame;
        [SerializeField] private Button _copy;
        [SerializeField] private Button _share;

        [Header("Tabs (FriendsTab order)")]
        [SerializeField] private Button[] _tabs = Array.Empty<Button>();
        [SerializeField] private Image[] _tabImages = Array.Empty<Image>();
        [SerializeField] private TMP_Text[] _tabLabels = Array.Empty<TMP_Text>();
        [SerializeField] private GameObject[] _tabMarks = Array.Empty<GameObject>();
        [SerializeField] private Sprite _tabActive;
        [SerializeField] private Sprite _tabIdle;
        [Tooltip("Label colour of the tabs / page buttons that are not selected (white on the blue kit buttons).")]
        [SerializeField] private Color _idleLabel = new Color(0.66f, 0.76f, 0.88f, 1f);
        [SerializeField] private AlienDefense.UI.MainMenu.NotificationBadgeView _requestBadge;

        [Header("Tools")]
        [SerializeField] private GameObject _friendsTools;
        [SerializeField] private TMP_InputField _filter;
        [SerializeField] private Button _sort;
        [SerializeField] private TMP_Text _sortLabel;
        [SerializeField] private GameObject _addTools;
        [SerializeField] private TMP_InputField _search;
        [SerializeField] private Button _searchButton;
        [SerializeField] private Button _clearButton;
        [SerializeField] private GameObject _requestTools;
        [SerializeField] private Button _received;
        [SerializeField] private Image _receivedImage;
        [SerializeField] private TMP_Text _receivedLabel;
        [SerializeField] private Button _sent;
        [SerializeField] private Image _sentImage;
        [SerializeField] private TMP_Text _sentLabel;
        [SerializeField] private GameObject _blockedTools;

        [Header("Gifts (Phase 3)")]
        [SerializeField] private GameObject _giftTools;
        [SerializeField] private Button _giftSend;
        [SerializeField] private Image _giftSendImage;
        [SerializeField] private TMP_Text _giftSendLabel;
        [SerializeField] private Button _giftReceive;
        [SerializeField] private Image _giftReceiveImage;
        [SerializeField] private TMP_Text _giftReceiveLabel;
        [SerializeField] private Button _giftBulk;
        [SerializeField] private TMP_Text _giftBulkLabel;
        [SerializeField] private GameObject _giftBulkSpinner;
        [SerializeField] private AlienDefense.UI.MainMenu.NotificationBadgeView _giftBadge;
        [SerializeField] private Sprite _giftStateIcon;
        [SerializeField] private Sprite _friendsStateIcon;

        [Header("Body")]
        [SerializeField] private TMP_Text _headerLeft;
        [SerializeField] private TMP_Text _headerRight;
        [Tooltip("Optional daily progress bar under the header line (gift limits); hidden on the other pages.")]
        [SerializeField] private GameObject _headerBar;
        [SerializeField] private RectTransform _headerBarFill;
        [SerializeField] private SocialRecycledList _list;
        [SerializeField] private SocialFade _bodyFade;
        [SerializeField] private GameObject _stateRoot;
        [SerializeField] private Image _stateIcon;
        [SerializeField] private GameObject _stateSpinner;
        [SerializeField] private TMP_Text _stateText;
        [SerializeField] private Button _stateButton;
        [SerializeField] private TMP_Text _stateButtonLabel;
        [SerializeField] private GameObject _offlineStrip;
        [SerializeField] private TMP_Text _offlineText;
        [SerializeField, Min(0.5f)] private float _messageSeconds = 2.8f;

        private string _offlineMessage;
        private float _messageUntil = -1f;

        public event Action CloseClicked;
        public event Action RefreshClicked;
        public event Action PrivacyClicked;
        public event Action IdentityClicked;
        public event Action CopyClicked;
        public event Action ShareClicked;
        public event Action<FriendsTab> TabClicked;
        public event Action<string> FilterChanged;
        public event Action SortClicked;
        public event Action<string> SearchChanged;
        public event Action<string> SearchSubmitted;
        public event Action<bool> RequestPageClicked;
        public event Action StateButtonClicked;

        /// <summary>true = RECEIVE page.</summary>
        public event Action<bool> GiftPageClicked;
        public event Action GiftBulkClicked;

        public SocialRecycledList List => _list;
        public bool IsOpen => gameObject.activeInHierarchy;
        public string SearchInput => _search != null ? _search.text : string.Empty;
        public Transform Root => transform;

        private void Awake()
        {
            On(_close, () => CloseClicked?.Invoke());
            On(_refresh, () => RefreshClicked?.Invoke());
            On(_privacy, () => PrivacyClicked?.Invoke());
            On(_identity, () => IdentityClicked?.Invoke());
            On(_copy, () => CopyClicked?.Invoke());
            On(_share, () => ShareClicked?.Invoke());
            On(_sort, () => SortClicked?.Invoke());
            On(_searchButton, () => SearchSubmitted?.Invoke(SearchInput));
            On(_clearButton, () => { if (_search != null) _search.text = string.Empty; });
            On(_received, () => RequestPageClicked?.Invoke(false));
            On(_sent, () => RequestPageClicked?.Invoke(true));
            On(_stateButton, () => StateButtonClicked?.Invoke());
            On(_giftSend, () => GiftPageClicked?.Invoke(false));
            On(_giftReceive, () => GiftPageClicked?.Invoke(true));
            On(_giftBulk, () => GiftBulkClicked?.Invoke());
            for (int i = 0; i < _tabs.Length; i++)
            {
                var tab = (FriendsTab)i;
                On(_tabs[i], () => TabClicked?.Invoke(tab));
            }

            if (_filter != null) _filter.onValueChanged.AddListener(v => FilterChanged?.Invoke(v));
            if (_search != null)
            {
                _search.onValueChanged.AddListener(v =>
                {
                    if (_clearButton != null) _clearButton.gameObject.SetActive(!string.IsNullOrEmpty(v));
                    SearchChanged?.Invoke(v);
                });
                _search.onSubmit.AddListener(v => SearchSubmitted?.Invoke(v));
            }

            if (_clearButton != null) _clearButton.gameObject.SetActive(false);
        }

        private static void On(Button b, UnityEngine.Events.UnityAction action)
        {
            if (b != null) b.onClick.AddListener(action);
        }

        public void RequestOpen()
        {
            if (_modal != null) _modal.RequestOpen();
            else gameObject.SetActive(true);
        }

        public void Close()
        {
            if (_modal != null) _modal.Close();
            else gameObject.SetActive(false);
        }

        public void ClearInputs()
        {
            if (_search != null) _search.SetTextWithoutNotify(string.Empty);
            if (_filter != null) _filter.SetTextWithoutNotify(string.Empty);
            if (_clearButton != null) _clearButton.gameObject.SetActive(false);
        }

        public void SetReducedMotion(bool reduced)
        {
            if (_bodyFade != null) _bodyFade.ReducedMotion = reduced;
            if (_list != null) _list.ReducedMotion = reduced;
        }

        public void SetStatus(string text, Color color)
        {
            if (_statusText != null)
            {
                _statusText.text = text;
                _statusText.color = color;
            }

            if (_statusDot != null) _statusDot.color = color;
        }

        public void SetRefreshing(bool busy)
        {
            if (_refresh != null) _refresh.interactable = !busy;
            if (_refreshSpinner != null) _refreshSpinner.SetActive(busy);
        }

        public void SetIdentity(string name, string tag, string code, Sprite avatar, bool hasCode)
        {
            if (_identityName != null) _identityName.text = name;
            if (_identityTag != null) _identityTag.text = string.IsNullOrEmpty(tag) ? string.Empty : "#" + tag;
            if (_identityCode != null) _identityCode.text = code;
            if (_identityAvatar != null && avatar != null) _identityAvatar.sprite = avatar;
            if (_copy != null) _copy.interactable = hasCode;
            if (_share != null) _share.interactable = hasCode;
        }

        /// <summary>The equipped avatar frame (null = not known yet: the plain frame shows instead).</summary>
        public void SetIdentityFrame(Sprite frame)
        {
            if (_identityFrame != null)
            {
                _identityFrame.sprite = frame;
                _identityFrame.enabled = frame != null;
            }

            if (_identityPlainFrame != null) _identityPlainFrame.enabled = frame == null || _identityFrame == null;
        }

        public void SetTab(FriendsTab tab, bool animate)
        {
            for (int i = 0; i < _tabs.Length; i++)
            {
                bool on = i == (int)tab;
                if (i < _tabImages.Length && _tabImages[i] != null) _tabImages[i].sprite = on ? _tabActive : _tabIdle;
                if (i < _tabLabels.Length && _tabLabels[i] != null) _tabLabels[i].color = on ? Color.white : _idleLabel;
                if (i < _tabMarks.Length && _tabMarks[i] != null) _tabMarks[i].SetActive(on);
            }

            if (_friendsTools != null) _friendsTools.SetActive(tab == FriendsTab.Friends);
            if (_addTools != null) _addTools.SetActive(tab == FriendsTab.Add);
            if (_requestTools != null) _requestTools.SetActive(tab == FriendsTab.Requests);
            if (_blockedTools != null) _blockedTools.SetActive(tab == FriendsTab.Blocked);
            if (_giftTools != null) _giftTools.SetActive(tab == FriendsTab.Gifts);
            if (_stateIcon != null && _giftStateIcon != null && _friendsStateIcon != null) _stateIcon.sprite = tab == FriendsTab.Gifts ? _giftStateIcon : _friendsStateIcon;
            if (animate && _bodyFade != null) _bodyFade.Play();
        }

        public void SetRequestBadge(int? count)
        {
            if (_requestBadge == null) return;
            if (count.HasValue && count.Value > 0) _requestBadge.ShowCount(count.Value);
            else _requestBadge.Hide();
        }

        public void SetRequestPage(bool sent, string receivedLabel, string sentLabel)
        {
            if (_receivedImage != null) _receivedImage.sprite = sent ? _tabIdle : _tabActive;
            if (_sentImage != null) _sentImage.sprite = sent ? _tabActive : _tabIdle;
            if (_receivedLabel != null) _receivedLabel.text = receivedLabel;
            if (_sentLabel != null) _sentLabel.text = sentLabel;
        }

        public void SetGiftBadge(int? count)
        {
            if (_giftBadge == null) return;
            if (count.HasValue && count.Value > 0) _giftBadge.ShowCount(count.Value);
            else _giftBadge.Hide();
        }

        public void SetGiftPage(bool receive, string sendLabel, string receiveLabel)
        {
            if (_giftSendImage != null) _giftSendImage.sprite = receive ? _tabIdle : _tabActive;
            if (_giftReceiveImage != null) _giftReceiveImage.sprite = receive ? _tabActive : _tabIdle;
            if (_giftSendLabel != null) _giftSendLabel.text = sendLabel;
            if (_giftReceiveLabel != null) _giftReceiveLabel.text = receiveLabel;
        }

        /// <summary>SEND ALL / CLAIM ALL. Null label hides it.</summary>
        public void SetGiftBulk(string label, bool interactable, bool busy)
        {
            if (_giftBulk == null) return;
            _giftBulk.gameObject.SetActive(!string.IsNullOrEmpty(label));
            _giftBulk.interactable = interactable && !busy;
            if (_giftBulkLabel != null)
            {
                _giftBulkLabel.text = label ?? string.Empty;
                _giftBulkLabel.enabled = !busy;
            }

            if (_giftBulkSpinner != null) _giftBulkSpinner.SetActive(busy);
        }

        public void SetSort(string label)
        {
            if (_sortLabel != null) _sortLabel.text = label;
        }

        public void SetHeader(string left, string right)
        {
            if (_headerLeft != null) _headerLeft.text = left;
            if (_headerRight != null) _headerRight.text = right;
            SetHeaderProgress(-1f); // only the gift pages show the daily bar (they call SetHeaderProgress after this)
        }

        /// <summary>Daily limit progress 0..1 under the header line; &lt; 0 hides it.</summary>
        public void SetHeaderProgress(float fraction)
        {
            if (_headerBar != null) _headerBar.SetActive(fraction >= 0f);
            if (_headerBarFill == null || fraction < 0f) return;
            _headerBarFill.gameObject.SetActive(fraction > 0f);
            _headerBarFill.anchorMax = new Vector2(Mathf.Clamp(fraction, 0.03f, 1f), 1f);
        }

        public void SetOffline(string text)
        {
            _offlineMessage = text;
            if (_messageUntil < 0f) Strip(text, OfflineColor);
        }

        private static readonly Color OfflineColor = new Color(1f, 0.85f, 0.6f, 1f);

        /// <summary>Result of an action, inside the window (the offline note returns afterwards).</summary>
        public void ShowMessage(string text, bool success)
        {
            _messageUntil = Time.unscaledTime + _messageSeconds;
            Strip(text, success ? SocialText.Online : SocialText.Error);
        }

        private void Update()
        {
            if (_messageUntil < 0f || Time.unscaledTime < _messageUntil) return;
            _messageUntil = -1f;
            Strip(_offlineMessage, OfflineColor);
        }

        private void OnDisable()
        {
            _messageUntil = -1f;
            Strip(null, OfflineColor);
        }

        private void Strip(string text, Color color)
        {
            if (_offlineStrip != null) _offlineStrip.SetActive(!string.IsNullOrEmpty(text));
            if (_offlineText == null) return;
            _offlineText.text = text ?? string.Empty;
            _offlineText.color = color;
        }

        /// <summary>Empty text and no spinner hides the state area (the list shows).</summary>
        public void SetState(string text, bool spinner, string button)
        {
            bool show = spinner || !string.IsNullOrEmpty(text);
            if (_stateRoot != null) _stateRoot.SetActive(show);
            if (_stateSpinner != null) _stateSpinner.SetActive(spinner);
            if (_stateIcon != null) _stateIcon.gameObject.SetActive(!spinner);
            if (_stateText != null) _stateText.text = text ?? string.Empty;
            if (_stateButton != null) _stateButton.gameObject.SetActive(!string.IsNullOrEmpty(button));
            if (_stateButtonLabel != null) _stateButtonLabel.text = button ?? string.Empty;
        }
    }
}
