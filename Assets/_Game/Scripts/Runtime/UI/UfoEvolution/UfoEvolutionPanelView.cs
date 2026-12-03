using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.UfoEvolution
{
    /// <summary>UFO Evolution popup layout (built by AlienDefense/Meta/3. Setup UFO Evolution): dim, panel, header,
    /// resource strip, the live 3D UFO preview, the evolution tree (MK-I -> MK-II -> MK-III -> 3 branches) and the
    /// detail box of the selected stage with its cost and the EVOLVE button. Also owns the EVOLVE button next to the
    /// Inventory UFO that opens it. Presentation only; logic is UfoEvolutionPanelPresenter.</summary>
    public sealed class UfoEvolutionPanelView : MonoBehaviour
    {
        [SerializeField]
        private GameObject _root;

        [SerializeField]
        private RectTransform _panel;

        [SerializeField]
        private TMP_Text _title;

        [SerializeField]
        private TMP_Text _subtitle;

        [SerializeField]
        private Button _closeButton;

        [SerializeField]
        private Button _dimButton;

        [SerializeField]
        private Image[] _resourceIcons = Array.Empty<Image>();

        [SerializeField]
        private TMP_Text[] _resourceLabels = Array.Empty<TMP_Text>();

        [SerializeField]
        private RawImage _preview;

        [SerializeField]
        private TMP_Text _previewLabel;

        [SerializeField]
        private UfoEvolutionNodeView[] _nodes = Array.Empty<UfoEvolutionNodeView>();

        [Header("Detail")]
        [SerializeField]
        private TMP_Text _detailName;

        [SerializeField]
        private TMP_Text _detailStats;

        [SerializeField]
        private TMP_Text _detailSkill;

        [SerializeField]
        private GameObject[] _costSlots = Array.Empty<GameObject>();

        [SerializeField]
        private Image[] _costIcons = Array.Empty<Image>();

        [SerializeField]
        private TMP_Text[] _costLabels = Array.Empty<TMP_Text>();

        [SerializeField]
        private Button _actionButton;

        [SerializeField]
        private Image _actionImage;

        [SerializeField]
        private TMP_Text _actionLabel;

        [SerializeField]
        private TMP_Text _reason;

        [Header("Opener (Inventory)")]
        [SerializeField]
        private Button _openButton;

        [SerializeField]
        private TMP_Text _openLabel;

        [SerializeField]
        private GameObject _openDot;

        [SerializeField]
        private Color _actionReady = new Color(0.3f, 0.78f, 0.27f);

        [SerializeField]
        private Color _actionDisabled = new Color(0.62f, 0.66f, 0.72f);

        [SerializeField]
        private Color _costMissing = new Color(0.85f, 0.2f, 0.2f);

        [SerializeField]
        private Color _costOk = new Color(0.14f, 0.2f, 0.29f);

        private Tween _openTween;

        public event Action CloseRequested;
        public event Action OpenRequested;
        public event Action ActionRequested;

        public bool IsOpen => _root != null && _root.activeSelf;
        public RawImage Preview => _preview;
        public int NodeCount => _nodes.Length;
        public int ResourceSlotCount => Mathf.Min(_resourceIcons.Length, _resourceLabels.Length);
        public int CostSlotCount => Mathf.Min(_costSlots.Length, Mathf.Min(_costIcons.Length, _costLabels.Length));
        public RectTransform ActionRect => _actionButton != null ? (RectTransform)_actionButton.transform : null;

        public UfoEvolutionNodeView GetNode(int index) => index >= 0 && index < _nodes.Length ? _nodes[index] : null;

        private void Awake()
        {
            if (_closeButton != null)
            {
                _closeButton.onClick.AddListener(() => CloseRequested?.Invoke());
            }

            if (_dimButton != null)
            {
                _dimButton.onClick.AddListener(() => CloseRequested?.Invoke());
            }

            if (_openButton != null)
            {
                _openButton.onClick.AddListener(() => OpenRequested?.Invoke());
            }

            if (_actionButton != null)
            {
                _actionButton.onClick.AddListener(() => ActionRequested?.Invoke());
            }
        }

        private void OnDestroy()
        {
            _openTween?.Kill();
        }

        public void Open()
        {
            if (_root == null)
            {
                return;
            }

            _root.SetActive(true);
            _openTween?.Kill();
            if (_panel != null)
            {
                _panel.localScale = Vector3.one * 0.9f;
                _openTween = _panel.DOScale(1f, 0.22f).SetEase(Ease.OutBack).SetUpdate(true).SetLink(gameObject);
            }
        }

        public void Close()
        {
            _openTween?.Kill();
            if (_panel != null)
            {
                _panel.localScale = Vector3.one;
            }

            if (_root != null)
            {
                _root.SetActive(false);
            }
        }

        public void SetHeader(string title, string subtitle)
        {
            if (_title != null)
            {
                _title.text = title;
            }

            if (_subtitle != null)
            {
                _subtitle.text = subtitle;
            }
        }

        public void SetResource(int slot, Sprite icon, string amount)
        {
            if (slot < 0 || slot >= ResourceSlotCount)
            {
                return;
            }

            if (_resourceIcons[slot] != null)
            {
                _resourceIcons[slot].sprite = icon;
                _resourceIcons[slot].enabled = icon != null;
            }

            if (_resourceLabels[slot] != null)
            {
                _resourceLabels[slot].text = amount;
            }
        }

        public void SetPreviewLabel(string text)
        {
            if (_previewLabel != null)
            {
                _previewLabel.text = text;
            }
        }

        public void SetDetail(string name, string stats, string skill)
        {
            if (_detailName != null)
            {
                _detailName.text = name;
            }

            if (_detailStats != null)
            {
                _detailStats.text = stats;
            }

            if (_detailSkill != null)
            {
                _detailSkill.text = skill;
                _detailSkill.gameObject.SetActive(!string.IsNullOrEmpty(skill));
            }
        }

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

        public void SetCost(int slot, Sprite icon, string amount, bool enough)
        {
            if (slot < 0 || slot >= CostSlotCount)
            {
                return;
            }

            _costSlots[slot].SetActive(true);
            _costIcons[slot].sprite = icon;
            _costIcons[slot].enabled = icon != null;
            _costLabels[slot].text = amount;
            _costLabels[slot].color = enough ? _costOk : _costMissing;
        }

        /// <param name="visible">False hides the button (current / evolved stage).</param>
        public void SetAction(bool visible, bool interactable, string label, string reason)
        {
            if (_actionButton != null)
            {
                _actionButton.gameObject.SetActive(visible);
                _actionButton.interactable = interactable;
            }

            if (_actionImage != null)
            {
                _actionImage.color = interactable ? _actionReady : _actionDisabled;
            }

            if (_actionLabel != null)
            {
                _actionLabel.text = label;
            }

            if (_reason != null)
            {
                _reason.text = reason;
            }
        }

        public void SetOpener(bool visible, string label, bool dot)
        {
            if (_openButton != null)
            {
                _openButton.gameObject.SetActive(visible);
            }

            if (_openLabel != null)
            {
                _openLabel.text = label;
            }

            if (_openDot != null)
            {
                _openDot.SetActive(dot);
            }
        }
    }
}
