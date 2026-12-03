using System;
using AlienDefense.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Account
{
    /// <summary>GALACTIC IDENTITY - Commander Access Center (built by AccountCenterBuilder, menu 48). Pure view: it renders
    /// an IdentityViewModel and raises button events; AccountCenterPresenter decides everything.
    ///
    /// Hierarchy of the page: header, UFO hologram, YOUR COMMANDER card, the white "Continue with Google" button (the
    /// primary action, Google light-theme branding: the logo and colours never change - only the label, a spinner or a
    /// check beside it and the enabled state), a small Google Play Games status row, benefits, footer.
    ///
    /// Motion (unscaled time, no per-frame allocations): a short staged entrance, slow UFO hover + ring drift, a soft
    /// cyan halo around the Google card while it is the call to action, success ring flash / badge pop, error nudge.
    /// ReducedMotion shows every final state at once and keeps everything still.</summary>
    public sealed class AccountCenterView : MonoBehaviour
    {
        [SerializeField] private MenuModal _modal;
        [SerializeField] private CanvasGroup _windowGroup;

        [Header("Staged entrance")]
        [SerializeField] private CanvasGroup _heroGroup;
        [SerializeField] private CanvasGroup _commanderGroup;
        [SerializeField] private CanvasGroup _googleGroup;
        [SerializeField] private CanvasGroup _benefitsGroup;

        [Header("Header")]
        [SerializeField] private TMP_Text _headerTitle;
        [SerializeField] private TMP_Text _headerSubtitle;

        [Header("Hero")]
        [SerializeField] private RectTransform _ufo;
        [SerializeField] private RectTransform _holoRing;
        [SerializeField] private RectTransform _holoRingOuter;
        [SerializeField] private Image _ringFlash;

        [Header("Commander card")]
        [SerializeField] private Image _avatar;
        [SerializeField] private TMP_Text _accountTitle;
        [SerializeField] private TMP_Text _nameText;
        [SerializeField] private TMP_Text _levelText;
        [SerializeField] private TMP_Text _playerIdText;
        [SerializeField] private Button _copyButton;
        [SerializeField] private TMP_Text _copyFeedback;
        [SerializeField] private Image _statusChip;
        [SerializeField] private Image _statusIcon;
        [SerializeField] private RectTransform _statusSpinner;
        [SerializeField] private TMP_Text _statusText;
        [SerializeField] private Sprite _iconGuest;
        [SerializeField] private Sprite _iconConnected;
        [SerializeField] private Sprite _iconWarning;
        [SerializeField] private Image _successBadge;
        [SerializeField] private RectTransform[] _sparkles = Array.Empty<RectTransform>();

        [Header("Google account card")]
        [SerializeField] private RectTransform _googleCard;
        [SerializeField] private Image _googleHalo;
        [SerializeField] private Button _googleButton;
        [SerializeField] private CanvasGroup _googleButtonGroup;
        [SerializeField] private TMP_Text _googleLabel;
        [SerializeField] private Image _googleLogo;
        [SerializeField] private RectTransform _googleSpinner;
        [SerializeField] private Image _googleCheck;
        [SerializeField] private TMP_Text _cardMessage;
        [SerializeField] private Button _secondaryButton;
        [SerializeField] private TMP_Text _secondaryLabel;

        [Header("Google Play Games status")]
        [SerializeField] private TMP_Text _playGamesLine;
        [SerializeField] private Image _playGamesDot;
        [SerializeField] private RectTransform _playGamesSpinner;

        [Header("Footer")]
        [SerializeField] private Button _closeButton;
        [SerializeField] private Button _backButton;
        [SerializeField] private Button _privacyButton;
        [SerializeField] private Button _helpButton;
        [SerializeField] private Button _retryButton;
        [SerializeField] private TMP_Text _networkText;
        [SerializeField] private Image _networkDot;

        [Header("Overlays")]
        [SerializeField] private GameObject _conflictPanel;
        [SerializeField] private TMP_Text _conflictTitle;
        [SerializeField] private TMP_Text _conflictBody;
        [SerializeField] private Button _conflictBackButton;
        [SerializeField] private Button _conflictHelpButton;
        [SerializeField] private Button _conflictSwitchButton;
        [SerializeField] private GameObject _confirmPanel;
        [SerializeField] private TMP_Text _confirmTitle;
        [SerializeField] private TMP_Text _confirmBody;
        [SerializeField] private Button _confirmYesButton;
        [SerializeField] private TMP_Text _confirmYesLabel;
        [SerializeField] private Button _confirmNoButton;
        [SerializeField] private GameObject _infoPanel;
        [SerializeField] private TMP_Text _infoBody;
        [SerializeField] private Button _infoCloseButton;

        [Header("Commander actions (Identity 10)")]
        [SerializeField] private RectTransform _actionsRow;
        [SerializeField] private Button _editNameButton;
        [SerializeField] private Button _signOutButton;
        [SerializeField] private AlienDefense.UI.Profile.EditNamePopupView _editNamePopup;
        [SerializeField] private GameObject _consentPanel;
        [SerializeField] private TMP_Text _consentBody;
        [SerializeField] private Button _consentUseGoogleButton;
        [SerializeField] private Button _consentKeepButton;
        [SerializeField] private Button _consentEditButton;

        public static readonly Color ToneInfo = new Color(0.129f, 0.875f, 1f, 1f);      // #21DFFF
        public static readonly Color ToneSuccess = new Color(0.31f, 0.91f, 0.549f, 1f);  // #4FE88C
        public static readonly Color ToneWarning = new Color(1f, 0.776f, 0.353f, 1f);    // #FFC65A
        public static readonly Color ToneError = new Color(1f, 0.52f, 0.47f, 1f);
        public static readonly Color ToneNeutral = new Color(0.643f, 0.784f, 0.898f, 1f); // #A4C8E5

        private const float EntranceSeconds = 0.6f;
        private const float ActionsHalfGap = 222f;
        private float _openTime = -1f;
        private float _successTime = -1f;
        private float _errorTime = -1f;
        private float _copiedTime = -1f;
        private float _idleTime;
        private bool _statusBusy;
        private bool _googleBusy;
        private bool _googleInvites;
        private bool _playGamesBusy;
        private Vector2 _ufoRest;
        private Vector2 _commanderRest;
        private Vector2 _googleRest;
        private bool _restCaptured;
        private Action _confirmAction;

        public event Action CloseClicked;
        public event Action GoogleClicked;
        public event Action SecondaryClicked;
        public event Action CopyClicked;
        public event Action HelpClicked;
        public event Action PrivacyClicked;
        public event Action RetryClicked;
        public event Action ConflictSwitchClicked;
        public event Action EditNameClicked;
        public event Action SignOutClicked;
        public event Action EditNameBackRequested;

        /// <summary>"Use this name publicly?": 0 = Use Google Name, 1 = Keep Current Name, 2 = Edit Name.</summary>
        public event Action<int> ConsentChosen;

        /// <summary>Settings > Other > Reduced motion: final states at once, no hover / drift / halo pulse / sparkles.</summary>
        public bool ReducedMotion { get; set; }

        public bool IsOpen => gameObject.activeSelf;
        public bool IsConfirmOpen => _confirmPanel != null && _confirmPanel.activeSelf;
        public bool IsConflictOpen => _conflictPanel != null && _conflictPanel.activeSelf;
        public bool IsConsentOpen => _consentPanel != null && _consentPanel.activeSelf;
        public bool IsEditNameOpen => _editNamePopup != null && _editNamePopup.IsOpen;
        public AlienDefense.UI.Profile.EditNamePopupView EditNamePopup => _editNamePopup;

        private void Awake()
        {
            Hook(_closeButton, () => CloseClicked?.Invoke());
            Hook(_backButton, () => CloseClicked?.Invoke());
            Hook(_googleButton, () => GoogleClicked?.Invoke());
            Hook(_secondaryButton, () => SecondaryClicked?.Invoke());
            Hook(_copyButton, () => CopyClicked?.Invoke());
            Hook(_helpButton, () => HelpClicked?.Invoke());
            Hook(_privacyButton, () => PrivacyClicked?.Invoke());
            Hook(_retryButton, () => RetryClicked?.Invoke());
            Hook(_conflictBackButton, HideConflict);
            Hook(_conflictHelpButton, () => HelpClicked?.Invoke());
            Hook(_conflictSwitchButton, () => ConflictSwitchClicked?.Invoke());
            Hook(_confirmNoButton, HideConfirm);
            Hook(_confirmYesButton, ConfirmYes);
            Hook(_infoCloseButton, HideInfo);
            Hook(_editNameButton, () => EditNameClicked?.Invoke());
            Hook(_signOutButton, () => SignOutClicked?.Invoke());
            Hook(_consentUseGoogleButton, () => ChooseConsent(0));
            Hook(_consentKeepButton, () => ChooseConsent(1));
            Hook(_consentEditButton, () => ChooseConsent(2));
        }

        private void ChooseConsent(int choice)
        {
            HideConsent();
            ConsentChosen?.Invoke(choice);
        }

        private static void Hook(Button b, UnityEngine.Events.UnityAction a)
        {
            if (b != null) b.onClick.AddListener(a);
        }

        private void OnEnable()
        {
            CaptureRest();
            _openTime = 0f;
            _successTime = _errorTime = _copiedTime = -1f;
            if (_copyFeedback != null) _copyFeedback.alpha = 0f;
            if (_ringFlash != null) SetAlpha(_ringFlash, 0f);
            if (_successBadge != null) _successBadge.rectTransform.localScale = Vector3.zero;
            foreach (RectTransform s in _sparkles) if (s != null) s.gameObject.SetActive(false);
            HideInfo();
            HideConfirm();
            HideConsent();
            if (_editNamePopup != null) _editNamePopup.Hide();
            if (_conflictPanel != null) _conflictPanel.SetActive(false);
            ApplyEntrance(ReducedMotion ? 1f : 0f);
            if (ReducedMotion) _openTime = -1f;
        }

        private void CaptureRest()
        {
            if (_restCaptured) return;
            _restCaptured = true;
            if (_ufo != null) _ufoRest = _ufo.anchoredPosition;
            if (_commanderGroup != null) _commanderRest = ((RectTransform)_commanderGroup.transform).anchoredPosition;
            if (_googleCard != null) _googleRest = _googleCard.anchoredPosition;
        }

        public void Show()
        {
            if (_modal != null) _modal.RequestOpen();
            else gameObject.SetActive(true);
        }

        public void Hide()
        {
            if (_modal != null) _modal.Close();
            else gameObject.SetActive(false);
        }

        /// <summary>Android back: closes the top overlay first, then the screen.</summary>
        public bool TryHandleBack()
        {
            if (!IsOpen) return false;
            if (IsConfirmOpen)
            {
                HideConfirm();
                return true;
            }

            if (_infoPanel != null && _infoPanel.activeSelf)
            {
                HideInfo();
                return true;
            }

            if (IsEditNameOpen)
            {
                // the presenter decides what Cancel means (it may also close the page when opened from the Profile)
                EditNameBackRequested?.Invoke();
                return true;
            }

            if (IsConsentOpen)
            {
                HideConsent(); // no answer = asked again later; nothing published
                return true;
            }

            if (IsConflictOpen)
            {
                HideConflict();
                return true;
            }

            CloseClicked?.Invoke();
            return true;
        }

        // ------------------------------------------------------------------ content

        public void SetCommander(Sprite avatar, string displayName, string levelLine, string shortId, bool canCopy)
        {
            if (_avatar != null && avatar != null) _avatar.sprite = avatar;
            if (_nameText != null) _nameText.text = displayName;
            if (_levelText != null) _levelText.text = levelLine;
            if (_playerIdText != null) _playerIdText.text = shortId;
            if (_copyButton != null) _copyButton.interactable = canCopy;
        }

        public void Render(IdentityViewModel m)
        {
            if (_headerTitle != null) _headerTitle.text = m.HeaderTitle;
            if (_headerSubtitle != null) _headerSubtitle.text = m.HeaderSubtitle;
            if (_accountTitle != null)
            {
                _accountTitle.text = m.AccountTitle;
                _accountTitle.color = m.AccountTitleConnected ? ToneSuccess : ToneWarning;
            }

            Color statusColor = ToneColor(m.StatusTone);
            if (_statusText != null)
            {
                _statusText.text = m.StatusText;
                _statusText.color = statusColor;
            }

            _statusBusy = m.StatusBusy;
            if (_statusSpinner != null) _statusSpinner.gameObject.SetActive(m.StatusBusy);
            if (_statusIcon != null)
            {
                _statusIcon.gameObject.SetActive(!m.StatusBusy);
                _statusIcon.sprite = m.StatusTone == IdentityTone.Success ? _iconConnected : m.StatusTone == IdentityTone.Warning ? _iconWarning : _iconGuest;
                _statusIcon.color = m.StatusTone == IdentityTone.Success ? Color.white : statusColor;
            }

            if (_statusChip != null) _statusChip.color = Color.Lerp(Color.white, statusColor, 0.35f);

            // ---- Google button: same white branded button in every state
            if (_googleButton != null) _googleButton.interactable = m.GoogleInteractable;
            // Disabled fades the CONTENT on the white button (fading the whole button showed the logo's white tile).
            float content = m.GoogleState == GoogleButtonState.Disabled ? 0.4f : 1f;
            if (_googleButtonGroup != null) _googleButtonGroup.alpha = 1f;
            if (_googleLogo != null) SetAlpha(_googleLogo, content);
            if (_googleLabel != null)
            {
                _googleLabel.text = m.GoogleLabel;
                _googleLabel.alpha = content;
            }

            _googleBusy = m.GoogleState == GoogleButtonState.Loading;
            if (_googleSpinner != null) _googleSpinner.gameObject.SetActive(_googleBusy);
            if (_googleCheck != null) _googleCheck.gameObject.SetActive(m.GoogleState == GoogleButtonState.Connected);
            _googleInvites = m.GoogleInvites;
            if (_googleHalo != null)
            {
                _googleHalo.color = WithAlpha(m.Connected ? ToneSuccess : ToneInfo, m.Connected ? 0.5f : m.GoogleInvites ? 0.45f : 0.22f);
            }

            if (_cardMessage != null)
            {
                _cardMessage.text = m.CardMessage;
                _cardMessage.color = m.CardTone == IdentityTone.Neutral ? ToneNeutral : ToneColor(m.CardTone);
            }

            if (_secondaryButton != null)
            {
                _secondaryButton.gameObject.SetActive(m.SecondaryVisible);
                _secondaryButton.interactable = m.SecondaryInteractable;
            }

            if (_secondaryLabel != null) _secondaryLabel.text = m.SecondaryLabel;

            // ---- Play Games status row
            if (_playGamesLine != null)
            {
                _playGamesLine.text = m.PlayGamesLine;
                _playGamesLine.color = m.PlayGamesTone == IdentityTone.Neutral ? ToneNeutral : ToneColor(m.PlayGamesTone);
            }

            _playGamesBusy = m.PlayGamesBusy;
            if (_playGamesSpinner != null) _playGamesSpinner.gameObject.SetActive(m.PlayGamesBusy);
            if (_playGamesDot != null)
            {
                _playGamesDot.gameObject.SetActive(!m.PlayGamesBusy);
                _playGamesDot.color = ToneColor(m.PlayGamesTone);
            }

            if (_retryButton != null)
            {
                _retryButton.gameObject.SetActive(m.RetryConnectionVisible);
                _retryButton.interactable = m.RetryConnectionInteractable;
            }

            if (_networkText != null)
            {
                _networkText.text = m.NetworkLine;
                _networkText.color = ToneColor(m.NetworkTone);
            }

            if (_networkDot != null) _networkDot.color = ToneColor(m.NetworkTone);

            // ---- Commander actions: one centred button, or two side by side (no empty slot when Sign Out is hidden)
            bool edit = m.EditNameVisible && _editNameButton != null;
            bool signOut = m.SignOutVisible && _signOutButton != null;
            if (_editNameButton != null)
            {
                _editNameButton.gameObject.SetActive(edit);
                _editNameButton.interactable = m.EditNameInteractable;
                ((RectTransform)_editNameButton.transform).anchoredPosition = new Vector2(signOut ? -ActionsHalfGap : 0f, 0f);
            }

            if (_signOutButton != null)
            {
                _signOutButton.gameObject.SetActive(signOut);
                _signOutButton.interactable = m.SignOutInteractable;
                ((RectTransform)_signOutButton.transform).anchoredPosition = new Vector2(edit ? ActionsHalfGap : 0f, 0f);
            }

            if (_actionsRow != null) _actionsRow.gameObject.SetActive(edit || signOut);
            if (_conflictSwitchButton != null) _conflictSwitchButton.gameObject.SetActive(m.ConflictSwitchAvailable);

            if (m.ShowConflict && !IsConflictOpen) ShowConflict(GalacticIdentityModel.ConflictTitle, GalacticIdentityModel.ConflictBody);
            if (!m.Connected)
            {
                // no leftover celebration once the identity is not (or no longer) connected
                _successTime = -1f;
                if (_successBadge != null) _successBadge.rectTransform.localScale = Vector3.zero;
                if (_ringFlash != null) SetAlpha(_ringFlash, 0f);
                foreach (RectTransform s in _sparkles) if (s != null) s.gameObject.SetActive(false);
            }
            else if (_successBadge != null && _successTime < 0f)
            {
                _successBadge.rectTransform.localScale = Vector3.one;
            }
        }

        /// <summary>No dead buttons: Privacy Policy is disabled (greyed) when no URL is configured.</summary>
        public void SetPrivacyAvailable(bool available)
        {
            if (_privacyButton != null) _privacyButton.interactable = available;
        }

        public void ShowCopied(string text)
        {
            if (_copyFeedback == null) return;
            _copyFeedback.text = text;
            _copiedTime = 0f;
        }

        public void ShowInfo(string body)
        {
            if (_infoPanel == null) return;
            if (_infoBody != null) _infoBody.text = body;
            _infoPanel.SetActive(true);
        }

        public void HideInfo()
        {
            if (_infoPanel != null) _infoPanel.SetActive(false);
        }

        public void ShowConflict(string title, string body)
        {
            if (_conflictPanel == null) return;
            if (_conflictTitle != null) _conflictTitle.text = title;
            if (_conflictBody != null) _conflictBody.text = body;
            _conflictPanel.SetActive(true);
        }

        public void HideConflict()
        {
            if (_conflictPanel != null) _conflictPanel.SetActive(false);
        }

        /// <summary>Explicit confirmation for risky actions (account switch). The action runs at most once per prompt.</summary>
        public void Confirm(string title, string body, string yesLabel, Action onYes)
        {
            if (_confirmPanel == null) return;
            _confirmAction = onYes;
            if (_confirmTitle != null) _confirmTitle.text = title;
            if (_confirmBody != null) _confirmBody.text = body;
            if (_confirmYesLabel != null) _confirmYesLabel.text = yesLabel;
            _confirmPanel.SetActive(true);
        }

        /// <summary>"Use this name publicly?" with the public form of the Google name.</summary>
        public void ShowConsent(string body)
        {
            if (_consentPanel == null) return;
            if (_consentBody != null) _consentBody.text = body;
            _consentPanel.SetActive(true);
        }

        public void HideConsent()
        {
            if (_consentPanel != null) _consentPanel.SetActive(false);
        }

        public void HideConfirm()
        {
            _confirmAction = null;
            if (_confirmPanel != null) _confirmPanel.SetActive(false);
        }

        private void ConfirmYes()
        {
            Action a = _confirmAction;
            HideConfirm();
            a?.Invoke();
        }

        /// <summary>Server-confirmed success: ring flash, badge pop, sparkles (a calm static badge with ReducedMotion).</summary>
        public void PlaySuccess()
        {
            if (ReducedMotion)
            {
                if (_successBadge != null) _successBadge.rectTransform.localScale = Vector3.one;
                return;
            }

            _successTime = 0f;
            foreach (RectTransform s in _sparkles) if (s != null) s.gameObject.SetActive(true);
        }

        /// <summary>A short nudge of the Google card (nothing with ReducedMotion - the message carries the error).</summary>
        public void PlayError()
        {
            if (!ReducedMotion) _errorTime = 0f;
        }

        // ------------------------------------------------------------------ animation

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (_openTime >= 0f)
            {
                _openTime += dt;
                ApplyEntrance(_openTime / EntranceSeconds);
                if (_openTime >= EntranceSeconds) _openTime = -1f;
            }

            if (!ReducedMotion)
            {
                _idleTime += dt;
                if (_ufo != null && _openTime < 0f)
                {
                    _ufo.anchoredPosition = _ufoRest + new Vector2(0f, Mathf.Sin(_idleTime * 1.9f) * 10f);
                    _ufo.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(_idleTime * 0.9f) * 2f);
                }

                if (_holoRing != null) _holoRing.localRotation = Quaternion.Euler(0f, 0f, -_idleTime * 9f);
                if (_holoRingOuter != null) _holoRingOuter.localRotation = Quaternion.Euler(0f, 0f, _idleTime * 4f);
                if (_googleHalo != null && _googleInvites) SetAlpha(_googleHalo, 0.3f + 0.25f * (0.5f + 0.5f * Mathf.Sin(_idleTime * 2.6f)));
            }

            float spin = -(ReducedMotion ? 90f : 280f) * dt;
            if (_statusBusy && _statusSpinner != null) _statusSpinner.Rotate(0f, 0f, spin);
            if (_googleBusy && _googleSpinner != null) _googleSpinner.Rotate(0f, 0f, spin);
            if (_playGamesBusy && _playGamesSpinner != null) _playGamesSpinner.Rotate(0f, 0f, spin);

            if (_successTime >= 0f)
            {
                _successTime += dt;
                float t = Mathf.Clamp01(_successTime / 1.2f);
                if (_ringFlash != null) SetAlpha(_ringFlash, Mathf.Sin(t * Mathf.PI) * 0.7f);
                if (_successBadge != null)
                {
                    float p = Mathf.Clamp01(_successTime / 0.45f);
                    float s = p < 0.7f ? Mathf.Lerp(0f, 1.15f, p / 0.7f) : Mathf.Lerp(1.15f, 1f, (p - 0.7f) / 0.3f);
                    _successBadge.rectTransform.localScale = Vector3.one * s;
                }

                for (int i = 0; i < _sparkles.Length; i++)
                {
                    RectTransform sp = _sparkles[i];
                    if (sp == null) continue;
                    float angle = (i / (float)Mathf.Max(1, _sparkles.Length)) * Mathf.PI * 2f + 0.4f;
                    float r = Mathf.Lerp(40f, 200f, t);
                    sp.anchoredPosition = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * r;
                    sp.localScale = Vector3.one * Mathf.Lerp(1f, 0.2f, t);
                    var img = sp.GetComponent<Image>();
                    if (img != null) SetAlpha(img, 1f - t);
                }

                if (t >= 1f)
                {
                    _successTime = -1f;
                    foreach (RectTransform sp in _sparkles) if (sp != null) sp.gameObject.SetActive(false);
                }
            }

            if (_errorTime >= 0f && _googleCard != null)
            {
                _errorTime += dt;
                float t = _errorTime / 0.35f;
                _googleCard.anchoredPosition = _googleRest + new Vector2(Mathf.Sin(t * Mathf.PI * 6f) * 10f * (1f - Mathf.Clamp01(t)), 0f);
                if (t >= 1f)
                {
                    _errorTime = -1f;
                    _googleCard.anchoredPosition = _googleRest;
                }
            }

            if (_copiedTime >= 0f && _copyFeedback != null)
            {
                _copiedTime += dt;
                _copyFeedback.alpha = _copiedTime < 1.2f ? 1f : Mathf.Clamp01(1f - (_copiedTime - 1.2f) / 0.4f);
                if (_copiedTime > 1.6f) _copiedTime = -1f;
            }
        }

        /// <summary>Staged entrance at progress t (0..1): backdrop, ring + UFO, Commander card, Google card, the rest.</summary>
        private void ApplyEntrance(float t)
        {
            t = Mathf.Clamp01(t);
            if (_windowGroup != null) _windowGroup.alpha = Stage(t, 0f, 0.25f);
            float hero = Stage(t, 0.1f, 0.5f);
            if (_heroGroup != null) _heroGroup.alpha = hero;
            if (_holoRing != null) _holoRing.localScale = Vector3.one * Mathf.Lerp(0.82f, 1f, Ease(hero));
            if (_ufo != null) _ufo.anchoredPosition = _ufoRest + new Vector2(0f, Mathf.Lerp(-40f, 0f, Ease(Stage(t, 0.2f, 0.6f))));
            float card = Stage(t, 0.3f, 0.7f);
            if (_commanderGroup != null)
            {
                _commanderGroup.alpha = card;
                ((RectTransform)_commanderGroup.transform).anchoredPosition = _commanderRest + new Vector2(Mathf.Lerp(60f, 0f, Ease(card)), 0f);
            }

            float google = Stage(t, 0.42f, 0.82f);
            if (_googleGroup != null) _googleGroup.alpha = google;
            if (_googleCard != null) _googleCard.anchoredPosition = _googleRest + new Vector2(0f, Mathf.Lerp(-36f, 0f, Ease(google)));
            if (_benefitsGroup != null) _benefitsGroup.alpha = Stage(t, 0.6f, 1f);
        }

        private static float Stage(float t, float from, float to) => Mathf.Clamp01((t - from) / Mathf.Max(0.0001f, to - from));
        private static float Ease(float x) => 1f - (1f - x) * (1f - x) * (1f - x);

        public static Color ToneColor(IdentityTone tone)
        {
            switch (tone)
            {
                case IdentityTone.Info: return ToneInfo;
                case IdentityTone.Success: return ToneSuccess;
                case IdentityTone.Warning: return ToneWarning;
                case IdentityTone.Error: return ToneError;
                default: return ToneNeutral;
            }
        }

        private static Color WithAlpha(Color c, float a)
        {
            c.a = a;
            return c;
        }

        private static void SetAlpha(Graphic g, float a)
        {
            Color c = g.color;
            c.a = a;
            g.color = c;
        }
    }
}
