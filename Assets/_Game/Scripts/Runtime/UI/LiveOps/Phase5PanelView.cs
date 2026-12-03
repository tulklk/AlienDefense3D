using System;
using System.Collections.Generic;
using AlienDefense.UI.Social;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.LiveOps
{
    /// <summary>Data of one list row (no allocation-heavy bindings: one plain object per row, reused by the presenters).</summary>
    public sealed class Phase5Row
    {
        public string Key;
        public Sprite Icon;
        public string Title;
        public string Subtitle;
        public string Value;
        public string Primary;
        public bool PrimaryEnabled = true;
        public string Secondary;
        public float Progress = -1f;
        public bool Highlight;
    }

    /// <summary>Shared Phase 5 screen (Clan Center, Arena, Season Pass): own overlay canvas, header with icon / headline / progress, up
    /// to 4 tabs, optional input row, pooled list with section headers, status line + retry, up to 3 footer buttons and a confirmation
    /// dialog for destructive actions. Pure view.</summary>
    public sealed class Phase5PanelView : MonoBehaviour
    {
        [SerializeField] private GameObject _root;
        [SerializeField] private SocialFade _fade;
        [SerializeField] private Button _close;
        [SerializeField] private Button _backdrop;
        [SerializeField] private TextMeshProUGUI _title;
        [SerializeField] private Image _headerIcon;
        [SerializeField] private TextMeshProUGUI _headline;
        [SerializeField] private TextMeshProUGUI _subline;
        [SerializeField] private GameObject _progressRoot;
        [SerializeField] private Image _progressFill;
        [SerializeField] private TextMeshProUGUI _progressText;
        [SerializeField] private Button[] _tabs = Array.Empty<Button>();
        [SerializeField] private TextMeshProUGUI[] _tabLabels = Array.Empty<TextMeshProUGUI>();
        [SerializeField] private Image[] _tabBackgrounds = Array.Empty<Image>();
        [SerializeField] private Sprite _tabActive;
        [SerializeField] private Sprite _tabIdle;
        [SerializeField] private GameObject _inputRow;
        [SerializeField] private TMP_InputField _input;
        [SerializeField] private TMP_InputField _input2;
        [SerializeField] private ScrollRect _scroll;
        [SerializeField] private RectTransform _content;
        [SerializeField] private Phase5RowView _rowTemplate;
        [SerializeField] private TextMeshProUGUI _sectionTemplate;
        [SerializeField] private TextMeshProUGUI _status;
        [SerializeField] private GameObject _spinner;
        [SerializeField] private Button _retry;
        [SerializeField] private Button[] _footer = Array.Empty<Button>();
        [SerializeField] private TextMeshProUGUI[] _footerLabels = Array.Empty<TextMeshProUGUI>();
        [SerializeField] private GameObject _confirmRoot;
        [SerializeField] private TextMeshProUGUI _confirmText;
        [SerializeField] private Button _confirmOk;
        [SerializeField] private Button _confirmCancel;

        private readonly List<Phase5RowView> _rows = new List<Phase5RowView>(32);
        private readonly List<TextMeshProUGUI> _sections = new List<TextMeshProUGUI>(6);
        private int _rowsUsed, _sectionsUsed, _order;
        private Action _onConfirm;

        public event Action CloseClicked;
        public event Action RetryClicked;
        public event Action<int> TabClicked;
        public event Action<int> FooterClicked;
        public event Action<string> RowPrimary;
        public event Action<string> RowSecondary;

        public bool IsOpen => _root != null && _root.activeSelf;
        public bool IsConfirming => _confirmRoot != null && _confirmRoot.activeSelf;
        public string Input1 => _input != null ? _input.text : string.Empty;
        public string Input2 => _input2 != null ? _input2.text : string.Empty;

        private void Awake()
        {
            if (_close != null) _close.onClick.AddListener(() => CloseClicked?.Invoke());
            if (_backdrop != null) _backdrop.onClick.AddListener(() => CloseClicked?.Invoke());
            if (_retry != null) _retry.onClick.AddListener(() => RetryClicked?.Invoke());
            for (int i = 0; i < _tabs.Length; i++) { int k = i; if (_tabs[i] != null) _tabs[i].onClick.AddListener(() => TabClicked?.Invoke(k)); }
            for (int i = 0; i < _footer.Length; i++) { int k = i; if (_footer[i] != null) _footer[i].onClick.AddListener(() => FooterClicked?.Invoke(k)); }
            if (_confirmOk != null) _confirmOk.onClick.AddListener(() => { Action a = _onConfirm; HideConfirm(); a?.Invoke(); });
            if (_confirmCancel != null) _confirmCancel.onClick.AddListener(HideConfirm);
            if (_rowTemplate != null) _rowTemplate.gameObject.SetActive(false);
            if (_sectionTemplate != null) _sectionTemplate.gameObject.SetActive(false);
            if (_input != null) _input.richText = false;
            if (_input2 != null) _input2.richText = false;
            HideConfirm();
        }

        public void SetOpen(bool open)
        {
            if (_root == null) return;
            _root.SetActive(open);
            if (!open) HideConfirm();
            if (open)
            {
                _fade?.Play();
                if (_scroll != null) _scroll.verticalNormalizedPosition = 1f;
            }
        }

        public void SetTitle(string title)
        {
            if (_title != null) _title.text = title;
        }

        public void SetHeader(Sprite icon, string headline, string subline, float progress01, string progressText)
        {
            if (_headerIcon != null && icon != null)
            {
                _headerIcon.sprite = icon;
                _headerIcon.preserveAspect = true;
            }

            if (_headline != null) { _headline.richText = false; _headline.text = headline ?? string.Empty; }
            if (_subline != null) { _subline.richText = false; _subline.text = subline ?? string.Empty; }
            if (_progressRoot != null) _progressRoot.SetActive(progress01 >= 0f);
            if (_progressFill != null && progress01 >= 0f) _progressFill.fillAmount = Mathf.Clamp01(progress01);
            if (_progressText != null) _progressText.text = progressText ?? string.Empty;
        }

        public void SetTabs(string[] labels, int selected)
        {
            for (int i = 0; i < _tabs.Length; i++)
            {
                bool on = labels != null && i < labels.Length && !string.IsNullOrEmpty(labels[i]);
                if (_tabs[i] != null) _tabs[i].gameObject.SetActive(on);
                if (!on) continue;
                if (i < _tabLabels.Length && _tabLabels[i] != null)
                {
                    _tabLabels[i].text = labels[i];
                    _tabLabels[i].color = i == selected ? new Color(0.45f, 1f, 0.55f) : new Color(0.72f, 0.84f, 0.91f);
                }

                if (i < _tabBackgrounds.Length && _tabBackgrounds[i] != null && _tabActive != null && _tabIdle != null) _tabBackgrounds[i].sprite = i == selected ? _tabActive : _tabIdle;
            }
        }

        public void SetInput(bool visible, string placeholder1, string placeholder2)
        {
            if (_inputRow != null) _inputRow.SetActive(visible);
            SetPlaceholder(_input, placeholder1);
            if (_input2 != null)
            {
                _input2.gameObject.SetActive(!string.IsNullOrEmpty(placeholder2));
                SetPlaceholder(_input2, placeholder2);
            }
        }

        private static void SetPlaceholder(TMP_InputField field, string text)
        {
            if (field != null && field.placeholder is TMP_Text t) t.text = text ?? string.Empty;
        }

        public void ClearInputs()
        {
            if (_input != null) _input.text = string.Empty;
            if (_input2 != null) _input2.text = string.Empty;
        }

        public void SetFooter(int index, string label, bool interactable)
        {
            if (index < 0 || index >= _footer.Length || _footer[index] == null) return;
            _footer[index].gameObject.SetActive(!string.IsNullOrEmpty(label));
            _footer[index].interactable = interactable;
            if (index < _footerLabels.Length && _footerLabels[index] != null) _footerLabels[index].text = label ?? string.Empty;
        }

        public void SetStatus(string text, bool busy, bool retry)
        {
            if (_status != null)
            {
                _status.gameObject.SetActive(!string.IsNullOrEmpty(text));
                _status.text = text ?? string.Empty;
            }

            if (_spinner != null) _spinner.SetActive(busy);
            if (_retry != null) _retry.gameObject.SetActive(retry);
        }

        public void BeginList()
        {
            _rowsUsed = 0;
            _sectionsUsed = 0;
            _order = 0;
        }

        public void AddSection(string title)
        {
            if (_sectionTemplate == null) return;
            if (_sectionsUsed >= _sections.Count) _sections.Add(Instantiate(_sectionTemplate, _content));
            TextMeshProUGUI s = _sections[_sectionsUsed++];
            s.text = title;
            s.gameObject.SetActive(true);
            s.transform.SetSiblingIndex(_order++);
        }

        public void AddRow(Phase5Row row)
        {
            if (_rowTemplate == null) return;
            if (_rowsUsed >= _rows.Count)
            {
                Phase5RowView v = Instantiate(_rowTemplate, _content);
                v.PrimaryClicked += k => RowPrimary?.Invoke(k);
                v.SecondaryClicked += k => RowSecondary?.Invoke(k);
                _rows.Add(v);
            }

            Phase5RowView view = _rows[_rowsUsed++];
            view.gameObject.SetActive(true);
            view.transform.SetSiblingIndex(_order++);
            view.Bind(row);
        }

        public void EndList()
        {
            for (int i = _rowsUsed; i < _rows.Count; i++) _rows[i].gameObject.SetActive(false);
            for (int i = _sectionsUsed; i < _sections.Count; i++) _sections[i].gameObject.SetActive(false);
        }

        public void Confirm(string text, Action onConfirm)
        {
            if (_confirmRoot == null) { onConfirm?.Invoke(); return; }
            _onConfirm = onConfirm;
            if (_confirmText != null) { _confirmText.richText = false; _confirmText.text = text; }
            _confirmRoot.SetActive(true);
        }

        public void HideConfirm()
        {
            _onConfirm = null;
            if (_confirmRoot != null) _confirmRoot.SetActive(false);
        }
    }
}
