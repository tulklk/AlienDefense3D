using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Profile
{
    /// <summary>The Player Profile screen (MainMenu Canvas/SafeArea/ProfileRoot, built by ProfileScreenBuilder,
    /// menu AlienDefense/Setup/44). Header + two pages (Profile: UFO hero + player card; Settings) + bottom bar.
    /// Dumb view: ProfilePresenter pushes real data; this only lays it out and animates (DOTween UI module is not
    /// referenced by this assembly - generic tweens only).</summary>
    public sealed class ProfileView : MonoBehaviour
    {
        public const string ProfileTitle = "Player Profile";
        public const string SettingsTitle = "Settings";

        [Header("Screen")]
        [SerializeField] private CanvasGroup _rootGroup;
        [SerializeField] private RectTransform _header;
        [SerializeField] private TMP_Text _title;
        [SerializeField] private CanvasGroup _profilePage;
        [SerializeField] private CanvasGroup _settingsPage;

        [Header("UFO hero")]
        [SerializeField] private RectTransform _hero;
        [SerializeField] private RectTransform _ufoFrame;
        [SerializeField] private RawImage _ufoPreviewImage;

        [Header("Player card")]
        [SerializeField] private RectTransform _card;
        [SerializeField] private Image _avatarImage;
        [SerializeField] private Button _changeAvatarButton;
        [SerializeField] private TMP_Text _levelText;
        [SerializeField] private TMP_Text _energyText;
        [SerializeField] private Image _energyFill;
        [SerializeField] private TMP_Text _nameText;
        [SerializeField] private Button _editNameButton;
        [SerializeField] private TMP_Text _idText;
        [SerializeField] private Button _copyIdButton;
        [SerializeField] private ProfileStatRowView _powerRow;
        [SerializeField] private ProfileStatRowView _buildingRow;
        [SerializeField] private ProfileStatRowView _campaignRow;
        [SerializeField] private ProfileStatRowView _damageRow;
        [SerializeField] private ProfileStatRowView _killsRow;

        [Header("Overlays")]
        [SerializeField] private EditNamePopupView _editNamePopup;
        [SerializeField] private CanvasGroup _toastGroup;
        [SerializeField] private TMP_Text _toastText;

        private Sequence _open;
        private Tween _close;
        private Tween _page;
        private Tween _toast;
        private Vector2 _cardRest;
        private bool _cardRestKnown;

        public event Action EditNameClicked;
        public event Action EditAvatarClicked;
        private bool _canChangeAvatar;
        public event Action CopyIdClicked;

        public EditNamePopupView EditNamePopup => _editNamePopup;
        public RawImage UfoPreviewImage => _ufoPreviewImage;
        public bool IsVisible => gameObject.activeSelf;
        public bool IsSettingsShown => _settingsPage != null && _settingsPage.gameObject.activeSelf;

        public void Configure(CanvasGroup rootGroup, RectTransform header, TMP_Text title, CanvasGroup profilePage,
            CanvasGroup settingsPage, RectTransform hero, RectTransform ufoFrame, RawImage ufoPreviewImage)
        {
            _rootGroup = rootGroup;
            _header = header;
            _title = title;
            _profilePage = profilePage;
            _settingsPage = settingsPage;
            _hero = hero;
            _ufoFrame = ufoFrame;
            _ufoPreviewImage = ufoPreviewImage;
        }

        public void ConfigureCard(RectTransform card, Image avatar, Button changeAvatar, TMP_Text level, TMP_Text energyText,
            Image energyFill, TMP_Text name, Button editName, TMP_Text id, Button copyId, ProfileStatRowView power,
            ProfileStatRowView building, ProfileStatRowView campaign, ProfileStatRowView damage, ProfileStatRowView kills)
        {
            _card = card;
            _avatarImage = avatar;
            _changeAvatarButton = changeAvatar;
            _levelText = level;
            _energyText = energyText;
            _energyFill = energyFill;
            _nameText = name;
            _editNameButton = editName;
            _idText = id;
            _copyIdButton = copyId;
            _powerRow = power;
            _buildingRow = building;
            _campaignRow = campaign;
            _damageRow = damage;
            _killsRow = kills;
        }

        public void ConfigureOverlays(EditNamePopupView editName, CanvasGroup toastGroup, TMP_Text toastText)
        {
            _editNamePopup = editName;
            _toastGroup = toastGroup;
            _toastText = toastText;
        }

        private void Awake()
        {
            _editNameButton?.onClick.AddListener(() => EditNameClicked?.Invoke());
            _changeAvatarButton?.onClick.AddListener(() => EditAvatarClicked?.Invoke());
            // the whole portrait is a button too (players tap the alien itself to change avatar / frame)
            if (_avatarImage != null)
            {
                _avatarImage.raycastTarget = true;
                Button portrait = _avatarImage.GetComponent<Button>() ?? _avatarImage.gameObject.AddComponent<Button>();
                portrait.transition = Selectable.Transition.ColorTint;
                portrait.onClick.AddListener(() => { if (_canChangeAvatar) EditAvatarClicked?.Invoke(); });
            }
            _copyIdButton?.onClick.AddListener(() => CopyIdClicked?.Invoke());
        }

        private void OnDestroy()
        {
            _open?.Kill();
            _page?.Kill();
            _toast?.Kill();
        }

        // ------------------------------------------------------------------ data

        public void SetIdentity(string displayName, string playerId, Sprite avatar, bool canChangeAvatar)
        {
            if (_nameText != null) _nameText.text = string.IsNullOrEmpty(displayName) ? "-" : displayName;
            if (_idText != null) _idText.text = "ID: " + (string.IsNullOrEmpty(playerId) ? "-" : playerId);
            if (_avatarImage != null && avatar != null) _avatarImage.sprite = avatar;
            _canChangeAvatar = canChangeAvatar;
            // the whole portrait is the button: the round badge in its corner is hidden (user request 2026-11-27)
            if (_changeAvatarButton != null) _changeAvatarButton.gameObject.SetActive(false);
        }

        public void SetLevel(int level)
        {
            if (_levelText != null) _levelText.text = "Level: " + Mathf.Max(1, level);
        }

        public void SetEnergy(int current, int max)
        {
            max = Mathf.Max(1, max);
            current = Mathf.Clamp(current, 0, max);
            if (_energyText != null) _energyText.text = current + "/" + max;
            if (_energyFill != null) _energyFill.fillAmount = current / (float)max;
        }

        public void SetStats(string power, string building, string campaign, string damage, string kills)
        {
            _powerRow?.SetValue(power);
            _buildingRow?.SetValue(building);
            _campaignRow?.SetValue(campaign);
            _damageRow?.SetValue(damage);
            _killsRow?.SetValue(kills);
        }

        // ------------------------------------------------------------------ pages

        /// <summary>Profile or Settings page, with a quick cross-fade + slight slide (0.2 s).</summary>
        public void ShowPage(bool settings, bool animate)
        {
            if (_title != null) _title.text = settings ? SettingsTitle : ProfileTitle;
            CanvasGroup show = settings ? _settingsPage : _profilePage;
            CanvasGroup hide = settings ? _profilePage : _settingsPage;
            _page?.Kill();
            if (hide != null) hide.gameObject.SetActive(false);
            if (show == null)
            {
                return;
            }

            show.gameObject.SetActive(true);
            if (!animate)
            {
                show.alpha = 1f;
                return;
            }

            show.alpha = 0f;
            var rect = (RectTransform)show.transform;
            Vector2 rest = Vector2.zero;
            rect.anchoredPosition = rest + new Vector2(settings ? 60f : -60f, 0f);
            CanvasGroup group = show;
            _page = DOTween.Sequence()
                .Join(DOTween.To(() => group.alpha, a => group.alpha = a, 1f, 0.2f))
                .Join(DOTween.To(() => rect.anchoredPosition, p => rect.anchoredPosition = p, rest, 0.2f).SetEase(Ease.OutQuad))
                .SetUpdate(true).SetLink(gameObject);
        }

        // ------------------------------------------------------------------ open / close

        /// <summary>Header fades in, the UFO frame scales 0.9 -> 1 and fades, the card slides up (all under 0.4 s).</summary>
        public void PlayOpen()
        {
            gameObject.SetActive(true);
            _close?.Kill();
            _open?.Kill();
            if (_card != null && !_cardRestKnown)
            {
                _cardRest = _card.anchoredPosition;
                _cardRestKnown = true;
            }

            if (_rootGroup != null)
            {
                _rootGroup.alpha = 0f;
                _rootGroup.interactable = true;
                _rootGroup.blocksRaycasts = true;
            }

            _open = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
            if (_rootGroup != null)
            {
                CanvasGroup root = _rootGroup;
                _open.Join(DOTween.To(() => root.alpha, a => root.alpha = a, 1f, 0.18f));
            }

            if (_ufoFrame != null)
            {
                Transform frame = _ufoFrame;
                frame.localScale = Vector3.one * 0.9f;
                _open.Join(frame.DOScale(1f, 0.32f).SetEase(Ease.OutBack));
            }

            if (_card != null)
            {
                RectTransform card = _card;
                card.anchoredPosition = _cardRest + new Vector2(0f, -90f);
                _open.Join(DOTween.To(() => card.anchoredPosition, p => card.anchoredPosition = p, _cardRest, 0.3f).SetEase(Ease.OutCubic).SetDelay(0.05f));
            }

            _open.OnKill(SnapOpen);
        }

        /// <summary>Failsafe end state if a tween is killed early: fully visible, in place.</summary>
        private void SnapOpen()
        {
            if (_rootGroup != null) _rootGroup.alpha = 1f;
            if (_ufoFrame != null) _ufoFrame.localScale = Vector3.one;
            if (_card != null && _cardRestKnown) _card.anchoredPosition = _cardRest;
        }

        public void PlayClose(Action onComplete)
        {
            _open?.Kill();
            if (_rootGroup == null)
            {
                gameObject.SetActive(false);
                onComplete?.Invoke();
                return;
            }

            CanvasGroup root = _rootGroup;
            root.interactable = false;
            _close?.Kill();
            _close = DOTween.To(() => root.alpha, a => root.alpha = a, 0f, 0.15f).SetUpdate(true).SetLink(gameObject)
                .OnComplete(() =>
                {
                    gameObject.SetActive(false);
                    onComplete?.Invoke();
                });
        }

        public void ShowToast(string message, float seconds = 1.4f)
        {
            if (_toastGroup == null || _toastText == null)
            {
                return;
            }

            _toast?.Kill();
            _toastText.text = message;
            _toastGroup.gameObject.SetActive(true);
            CanvasGroup group = _toastGroup;
            group.alpha = 0f;
            _toast = DOTween.Sequence()
                .Append(DOTween.To(() => group.alpha, a => group.alpha = a, 1f, 0.15f))
                .AppendInterval(seconds)
                .Append(DOTween.To(() => group.alpha, a => group.alpha = a, 0f, 0.25f))
                .OnComplete(() => group.gameObject.SetActive(false))
                .SetUpdate(true).SetLink(gameObject);
        }
    }
}
