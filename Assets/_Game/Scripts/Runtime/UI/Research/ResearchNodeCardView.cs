using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Research
{
    /// <summary>One research track in the Research panel: icon, name, level bar, effect (now -> next), up to four
    /// cost chips and the RESEARCH button / lock reason. Pure view; ResearchPanelPresenter fills it.</summary>
    public sealed class ResearchNodeCardView : MonoBehaviour
    {
        [SerializeField]
        private Image _icon;

        [SerializeField]
        private TMP_Text _name;

        [SerializeField]
        private TMP_Text _level;

        [SerializeField]
        private Image _levelFill;

        [SerializeField]
        private TMP_Text _effect;

        [SerializeField]
        private GameObject[] _costSlots = Array.Empty<GameObject>();

        [SerializeField]
        private Image[] _costIcons = Array.Empty<Image>();

        [SerializeField]
        private TMP_Text[] _costLabels = Array.Empty<TMP_Text>();

        [SerializeField]
        private Button _button;

        [SerializeField]
        private Image _buttonImage;

        [SerializeField]
        private TMP_Text _buttonLabel;

        [SerializeField]
        private TMP_Text _lockLabel;

        [SerializeField]
        private Color _availableColor = new Color(0.30f, 0.78f, 0.27f);

        [SerializeField]
        private Color _disabledColor = new Color(0.62f, 0.66f, 0.72f);

        [SerializeField]
        private Color _affordableCost = new Color(0.14f, 0.2f, 0.29f);

        [SerializeField]
        private Color _missingCost = new Color(0.86f, 0.2f, 0.2f);

        private Action _onClick;

        public RectTransform ButtonRect => _button != null ? (RectTransform)_button.transform : null;

        private void Awake()
        {
            if (_button != null)
            {
                _button.onClick.AddListener(HandleClick);
            }
        }

        public void SetInfo(Sprite icon, string displayName, int level, int maxLevel, string effect)
        {
            if (_icon != null)
            {
                _icon.sprite = icon;
                _icon.enabled = icon != null;
            }

            if (_name != null)
            {
                _name.text = displayName;
            }

            if (_level != null)
            {
                _level.SetText("Lv {0}/{1}", level, maxLevel);
            }

            if (_levelFill != null)
            {
                _levelFill.fillAmount = maxLevel > 0 ? Mathf.Clamp01(level / (float)maxLevel) : 0f;
            }

            if (_effect != null)
            {
                _effect.text = effect;
            }
        }

        /// <summary>Hides every cost chip; call before <see cref="SetCost"/>.</summary>
        public void ClearCosts()
        {
            for (int i = 0; i < _costSlots.Length; i++)
            {
                if (_costSlots[i] != null)
                {
                    _costSlots[i].SetActive(false);
                }
            }
        }

        public void SetCost(int slot, Sprite icon, string amount, bool affordable)
        {
            if (slot < 0 || slot >= _costSlots.Length || _costSlots[slot] == null)
            {
                return;
            }

            _costSlots[slot].SetActive(true);
            if (slot < _costIcons.Length && _costIcons[slot] != null)
            {
                _costIcons[slot].sprite = icon;
                _costIcons[slot].enabled = icon != null;
            }

            if (slot < _costLabels.Length && _costLabels[slot] != null)
            {
                _costLabels[slot].text = amount;
                _costLabels[slot].color = affordable ? _affordableCost : _missingCost;
            }
        }

        /// <summary>Button state: enabled (green RESEARCH) when <paramref name="interactable"/>; otherwise grey with
        /// <paramref name="buttonText"/>. <paramref name="lockReason"/> (empty = hidden) explains a lock.</summary>
        public void SetAction(bool interactable, string buttonText, string lockReason, Action onClick)
        {
            _onClick = onClick;
            if (_button != null)
            {
                _button.interactable = interactable;
            }

            if (_buttonImage != null)
            {
                _buttonImage.color = interactable ? _availableColor : _disabledColor;
            }

            if (_buttonLabel != null)
            {
                _buttonLabel.text = buttonText;
            }

            if (_lockLabel != null)
            {
                _lockLabel.gameObject.SetActive(!string.IsNullOrEmpty(lockReason));
                _lockLabel.text = lockReason;
            }
        }

        private void HandleClick()
        {
            _onClick?.Invoke();
        }
    }
}
