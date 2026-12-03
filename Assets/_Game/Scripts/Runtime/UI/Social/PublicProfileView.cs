using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Social
{
    /// <summary>PLAYER PROFILE - commander identity card (prefab PublicPlayerProfilePanel, built by SocialUiBuilder). One view for
    /// every entry point: Friends Center, search, requests, rankings and the own profile. Overlay above the menu popups.</summary>
    public sealed class PublicProfileView : MonoBehaviour
    {
        /// <summary>Order of the statistic tiles.</summary>
        public enum Stat
        {
            Campaign,
            Rank,
            Zombies,
            Victories,
            Achievements,
            Friends
        }

        [SerializeField] private SocialFade _fade;
        [SerializeField] private Button _back;
        [SerializeField] private Button _close;
        [SerializeField] private Button _backdrop;
        [SerializeField] private CanvasGroup _content;

        [Header("Hero")]
        [SerializeField] private Image _avatar;
        [SerializeField] private GameObject _presenceRoot;
        [SerializeField] private Image _presenceDot;
        [SerializeField] private TMP_Text _name;
        [SerializeField] private TMP_Text _tag;
        [SerializeField] private TMP_Text _code;
        [SerializeField] private Button _copy;
        [SerializeField] private TMP_Text _level;
        [SerializeField] private TMP_Text _presence;

        [Header("Cosmetics (Phase 3)")]
        [SerializeField] private Image _frame;
        [SerializeField] private GameObject _strap;
        [SerializeField] private Image _titlePlate;
        [SerializeField] private TMP_Text _titleText;
        [SerializeField] private GameObject _showcaseRoot;
        [SerializeField] private Image[] _showcase = Array.Empty<Image>();
        [SerializeField] private Button _honors;

        [Header("Details")]
        [SerializeField] private GameObject _details;
        [SerializeField] private TMP_Text _power;
        [SerializeField] private RectTransform _campaignFill;
        [SerializeField] private TMP_Text _campaignText;
        [SerializeField] private GameObject _campaignRoot;
        [SerializeField] private TMP_Text[] _statValues = Array.Empty<TMP_Text>();
        [SerializeField] private TMP_Text _footnote;

        [Header("State")]
        [SerializeField] private GameObject _stateRoot;
        [SerializeField] private GameObject _spinner;
        [SerializeField] private TMP_Text _stateText;
        [SerializeField] private Button _retry;

        [Header("Actions")]
        [SerializeField] private TMP_Text _relation;
        [SerializeField] private Button _primary;
        [SerializeField] private Image _primaryImage;
        [SerializeField] private TMP_Text _primaryLabel;
        [SerializeField] private GameObject _primarySpinner;
        [SerializeField] private Button _secondary;
        [SerializeField] private Image _secondaryImage;
        [SerializeField] private TMP_Text _secondaryLabel;
        [SerializeField] private Button _block;
        [SerializeField] private TMP_Text _blockLabel;

        [Header("Button sprites")]
        [SerializeField] private Sprite _green;
        [SerializeField] private Sprite _blue;
        [SerializeField] private Sprite _red;
        [SerializeField] private Sprite _gray;

        public enum Tone
        {
            Green,
            Blue,
            Red,
            Gray
        }

        public event Action CloseClicked;
        public event Action CopyClicked;
        public event Action PrimaryClicked;
        public event Action SecondaryClicked;
        public event Action BlockClicked;
        public event Action RetryClicked;
        public event Action HonorsClicked;

        public bool IsOpen => gameObject.activeSelf;

        private void Awake()
        {
            On(_back, () => CloseClicked?.Invoke());
            On(_close, () => CloseClicked?.Invoke());
            On(_backdrop, () => CloseClicked?.Invoke());
            On(_copy, () => CopyClicked?.Invoke());
            On(_primary, () => PrimaryClicked?.Invoke());
            On(_secondary, () => SecondaryClicked?.Invoke());
            On(_block, () => BlockClicked?.Invoke());
            On(_retry, () => RetryClicked?.Invoke());
            On(_honors, () => HonorsClicked?.Invoke());
        }

        private static void On(Button b, UnityEngine.Events.UnityAction action)
        {
            if (b != null) b.onClick.AddListener(action);
        }

        public void Show()
        {
            bool wasOpen = IsOpen;
            gameObject.SetActive(true);
            if (!wasOpen && _fade != null) _fade.Play();
        }

        public void Hide() => gameObject.SetActive(false);

        public void SetReducedMotion(bool reduced)
        {
            if (_fade != null) _fade.ReducedMotion = reduced;
        }

        public void SetHero(Sprite avatar, string name, string tag, string code, string level, string presence, Color presenceColor, bool showPresence)
        {
            if (_avatar != null && avatar != null) _avatar.sprite = avatar;
            Set(_name, name);
            Set(_tag, string.IsNullOrEmpty(tag) ? string.Empty : "#" + tag);
            Set(_code, code);
            if (_copy != null) _copy.gameObject.SetActive(!string.IsNullOrEmpty(code));
            Set(_level, level);
            Set(_presence, presence);
            if (_presence != null)
            {
                _presence.color = presenceColor;
                _presence.gameObject.SetActive(showPresence);
            }

            if (_presenceRoot != null) _presenceRoot.SetActive(showPresence);
            if (_presenceDot != null) _presenceDot.color = presenceColor;
        }

        /// <summary>Equipped frame, title (empty = the COMMANDER IDENTITY strap) and up to three pinned achievement emblems.</summary>
        public void SetCosmetics(Sprite frame, string title, Color titleColor, Sprite[] showcase, bool honorsButton)
        {
            if (_frame != null)
            {
                _frame.sprite = frame;
                _frame.enabled = frame != null;
            }

            bool hasTitle = !string.IsNullOrEmpty(title);
            if (_strap != null) _strap.SetActive(!hasTitle);
            if (_titlePlate != null)
            {
                _titlePlate.gameObject.SetActive(hasTitle);
                _titlePlate.color = titleColor;
            }

            Set(_titleText, title);
            int shown = 0;
            for (int i = 0; i < _showcase.Length; i++)
            {
                Sprite s = showcase != null && i < showcase.Length ? showcase[i] : null;
                if (_showcase[i] == null) continue;
                _showcase[i].gameObject.SetActive(s != null);
                _showcase[i].sprite = s;
                if (s != null) shown++;
            }

            if (_showcaseRoot != null) _showcaseRoot.SetActive(shown > 0);
            if (_honors != null) _honors.gameObject.SetActive(honorsButton);
        }

        public void SetDetails(bool visible, string power)
        {
            if (_details != null) _details.SetActive(visible);
            Set(_power, power);
        }

        /// <summary>fraction &lt; 0 hides the progress bar (no meaningful denominator); the line stays while it has text.</summary>
        public void SetCampaign(float fraction, string text)
        {
            if (_campaignRoot != null) _campaignRoot.SetActive(fraction >= 0f || !string.IsNullOrEmpty(text));
            if (_campaignFill != null && _campaignFill.parent != null) _campaignFill.parent.gameObject.SetActive(fraction >= 0f);
            if (fraction >= 0f && _campaignFill != null)
            {
                _campaignFill.gameObject.SetActive(fraction > 0f);
                _campaignFill.anchorMax = new Vector2(Mathf.Clamp(fraction, 0.04f, 1f), 1f);
            }

            Set(_campaignText, text);
        }

        public void SetStat(Stat stat, string value, bool available)
        {
            int i = (int)stat;
            if (i >= _statValues.Length || _statValues[i] == null) return;
            _statValues[i].text = value;
            _statValues[i].color = available ? Color.white : SocialText.Muted;
        }

        public void SetFootnote(string text)
        {
            Set(_footnote, text);
            if (_footnote != null) _footnote.gameObject.SetActive(!string.IsNullOrEmpty(text));
        }

        public void SetState(string text, bool spinner, bool retry)
        {
            bool show = spinner || !string.IsNullOrEmpty(text);
            if (_stateRoot != null) _stateRoot.SetActive(show);
            if (_spinner != null) _spinner.SetActive(spinner);
            Set(_stateText, text);
            if (_retry != null) _retry.gameObject.SetActive(retry);
        }

        private bool _locked;

        /// <summary>Offline: the relationship buttons stay visible but cannot be used. Call before SetActions.</summary>
        public void SetLocked(bool locked) => _locked = locked;

        /// <summary>Null label hides a button.</summary>
        public void SetActions(string relation, string primary, Tone primaryTone, string secondary, Tone secondaryTone, string block, bool busy)
        {
            Set(_relation, relation);
            if (_relation != null) _relation.gameObject.SetActive(!string.IsNullOrEmpty(relation));
            Action(_primary, _primaryImage, _primaryLabel, primary, primaryTone, busy);
            if (_primarySpinner != null) _primarySpinner.SetActive(busy && !string.IsNullOrEmpty(primary));
            if (_primaryLabel != null) _primaryLabel.enabled = !busy;
            Action(_secondary, _secondaryImage, _secondaryLabel, secondary, secondaryTone, busy);
            if (_block != null)
            {
                _block.gameObject.SetActive(!string.IsNullOrEmpty(block));
                _block.interactable = !busy && !_locked;
            }

            Set(_blockLabel, block);
        }

        private void Action(Button b, Image image, TMP_Text label, string text, Tone tone, bool busy)
        {
            if (b == null) return;
            b.gameObject.SetActive(!string.IsNullOrEmpty(text));
            b.interactable = !busy && !_locked;
            if (image != null) image.sprite = tone == Tone.Green ? _green : tone == Tone.Blue ? _blue : tone == Tone.Red ? _red : _gray;
            Set(label, text);
        }

        private static void Set(TMP_Text label, string value)
        {
            if (label != null) label.text = value ?? string.Empty;
        }
    }
}
