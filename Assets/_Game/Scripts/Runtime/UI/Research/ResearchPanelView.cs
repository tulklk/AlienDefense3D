using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Research
{
    /// <summary>Research Lab popup layout (built by the editor tool AlienDefense/Meta/2. Build Research Panel):
    /// dim, panel, header, resource strip, four category tabs, a scrolling list of ResearchNodeCardViews and a
    /// "Research Center" button. Owns only presentation (open/close animation, tab colours); logic lives in
    /// ResearchPanelPresenter.</summary>
    public sealed class ResearchPanelView : MonoBehaviour
    {
        [SerializeField]
        private GameObject _root;

        [SerializeField]
        private CanvasGroup _dim;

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
        private Button _buildingButton;

        [SerializeField]
        private Button[] _tabs = Array.Empty<Button>();

        [SerializeField]
        private Image[] _tabImages = Array.Empty<Image>();

        [SerializeField]
        private TMP_Text[] _tabLabels = Array.Empty<TMP_Text>();

        [SerializeField]
        private GameObject[] _tabDots = Array.Empty<GameObject>();

        [SerializeField]
        private Image[] _resourceIcons = Array.Empty<Image>();

        [SerializeField]
        private TMP_Text[] _resourceLabels = Array.Empty<TMP_Text>();

        [SerializeField]
        private RectTransform _listContent;

        [SerializeField]
        private ScrollRect _scroll;

        [SerializeField]
        private ResearchNodeCardView _cardTemplate;

        [SerializeField]
        private Color _tabSelected = new Color(0.18f, 0.44f, 0.84f);

        [SerializeField]
        private Color _tabIdle = new Color(0.86f, 0.91f, 0.98f);

        [SerializeField]
        private Color _tabSelectedText = Color.white;

        [SerializeField]
        private Color _tabIdleText = new Color(0.14f, 0.2f, 0.29f);

        private Tween _openTween;

        public event Action CloseRequested;
        public event Action BuildingRequested;
        public event Action<int> TabSelected;

        public bool IsOpen => _root != null && _root.activeSelf;
        public RectTransform ListContent => _listContent;
        public ResearchNodeCardView CardTemplate => _cardTemplate;
        public int TabCount => _tabs.Length;
        public int ResourceSlotCount => Mathf.Min(_resourceIcons.Length, _resourceLabels.Length);

        private void Awake()
        {
            if (_closeButton != null)
            {
                _closeButton.onClick.AddListener(RaiseClose);
            }

            if (_dimButton != null)
            {
                _dimButton.onClick.AddListener(RaiseClose);
            }

            if (_buildingButton != null)
            {
                _buildingButton.onClick.AddListener(() => BuildingRequested?.Invoke());
            }

            for (int i = 0; i < _tabs.Length; i++)
            {
                int index = i;
                if (_tabs[i] != null)
                {
                    _tabs[i].onClick.AddListener(() => TabSelected?.Invoke(index));
                }
            }

            if (_cardTemplate != null)
            {
                _cardTemplate.gameObject.SetActive(false);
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

            if (_dim != null)
            {
                _dim.alpha = 1f;
            }

            if (_scroll != null)
            {
                _scroll.verticalNormalizedPosition = 1f;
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

        public void SetTab(int index, string label, bool selected, bool dot)
        {
            if (index < 0 || index >= _tabs.Length)
            {
                return;
            }

            if (index < _tabImages.Length && _tabImages[index] != null)
            {
                _tabImages[index].color = selected ? _tabSelected : _tabIdle;
            }

            if (index < _tabLabels.Length && _tabLabels[index] != null)
            {
                _tabLabels[index].text = label;
                _tabLabels[index].color = selected ? _tabSelectedText : _tabIdleText;
            }

            if (index < _tabDots.Length && _tabDots[index] != null)
            {
                _tabDots[index].SetActive(dot);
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

        private void RaiseClose()
        {
            CloseRequested?.Invoke();
        }
    }
}
