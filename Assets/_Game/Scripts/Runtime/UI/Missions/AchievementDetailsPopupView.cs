using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Missions
{
    /// <summary>Achievement details: large badge (frame + emblem, rotating rays, Legendary gold burst), name,
    /// description, "CURRENT TIER / NEXT", progress to the next tier, and one row per tier with its target, rewards and
    /// claim state (CLAIM button only on a ready tier).</summary>
    public sealed class AchievementDetailsPopupView : MonoBehaviour
    {
        [Serializable]
        public struct TierRow
        {
            public GameObject Root;
            public Image Frame;
            public TMP_Text Name;
            public TMP_Text Target;
            public TMP_Text Rewards;
            public TMP_Text State;
            public Button Claim;
        }

        [SerializeField] private RectTransform _window;
        [SerializeField] private Button _closeButton;
        [SerializeField] private Button _backdrop;
        [SerializeField] private Image _frame;
        [SerializeField] private Image _emblem;
        [SerializeField] private RectTransform _rays;
        [SerializeField] private Image _raysImage;
        [SerializeField] private RectTransform _burst;
        [SerializeField] private TMP_Text _name;
        [SerializeField] private TMP_Text _description;
        [SerializeField] private TMP_Text _tierLine;
        [SerializeField] private RectTransform _progressFill;
        [SerializeField] private TMP_Text _progressText;
        [SerializeField] private TierRow[] _rows = Array.Empty<TierRow>();

        private readonly string[] _rowIds = new string[4];
        private float _t;
        private float _popT = 1f;
        private bool _legendary;

        public event Action<string> ClaimClicked;
        public bool IsOpen => gameObject.activeSelf;
        public int RowCount => _rows.Length;

        private void Awake()
        {
            if (_closeButton != null) _closeButton.onClick.AddListener(Hide);
            if (_backdrop != null) _backdrop.onClick.AddListener(Hide);
            for (int i = 0; i < _rows.Length; i++)
            {
                int index = i;
                if (_rows[i].Claim != null) _rows[i].Claim.onClick.AddListener(() =>
                {
                    if (index < _rowIds.Length && !string.IsNullOrEmpty(_rowIds[index])) ClaimClicked?.Invoke(_rowIds[index]);
                });
            }
        }

        public void Show(string name, string description, Sprite frame, Sprite emblem, string tierLine, float progress01, string progressText,
            bool legendary, Color tierColor)
        {
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            _popT = 0f;
            _legendary = legendary;
            if (_name != null) _name.text = name;
            if (_description != null) _description.text = description;
            if (_frame != null) _frame.sprite = frame;
            if (_emblem != null)
            {
                _emblem.sprite = emblem;
                _emblem.enabled = emblem != null; // complete official badge: no emblem layer
            }
            if (_tierLine != null) _tierLine.text = tierLine;
            if (_progressFill != null) _progressFill.anchorMax = new Vector2(Mathf.Clamp01(progress01), 1f);
            if (_progressText != null) _progressText.text = progressText;
            if (_raysImage != null) _raysImage.color = new Color(tierColor.r, tierColor.g, tierColor.b, legendary ? 0.55f : 0.3f);
            if (_burst != null) _burst.gameObject.SetActive(legendary);
        }

        public void SetRow(int index, string missionId, Sprite frame, string name, string target, string rewards, string state, bool claimable, Color stateColor)
        {
            if (index < 0 || index >= _rows.Length) return;
            TierRow r = _rows[index];
            _rowIds[index] = claimable ? missionId : null;
            if (r.Root != null) r.Root.SetActive(true);
            if (r.Frame != null) r.Frame.sprite = frame;
            if (r.Name != null) r.Name.text = name;
            if (r.Target != null) r.Target.text = target;
            if (r.Rewards != null) r.Rewards.text = rewards;
            if (r.State != null)
            {
                r.State.gameObject.SetActive(!claimable);
                r.State.text = state;
                r.State.color = stateColor;
            }

            if (r.Claim != null) r.Claim.gameObject.SetActive(claimable);
        }

        public void HideRowsFrom(int index)
        {
            for (int i = Mathf.Max(0, index); i < _rows.Length; i++)
            {
                if (_rows[i].Root != null) _rows[i].Root.SetActive(false);
                if (i < _rowIds.Length) _rowIds[i] = null;
            }
        }

        public void Hide() => gameObject.SetActive(false);

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _t += dt;
            if (_rays != null) _rays.localRotation = Quaternion.Euler(0f, 0f, _t * (_legendary ? 22f : 10f));
            if (_burst != null && _legendary)
            {
                float p = Mathf.Repeat(_t * 0.6f, 1f);
                _burst.localScale = Vector3.one * Mathf.Lerp(0.7f, 1.25f, p);
            }

            if (_popT < 1f && _window != null)
            {
                _popT = Mathf.Min(1f, _popT + dt / 0.22f);
                float s = 1f + 2.2f * Mathf.Pow(_popT - 1f, 3f) + 1.2f * Mathf.Pow(_popT - 1f, 2f);
                _window.localScale = Vector3.one * Mathf.LerpUnclamped(0.85f, 1f, s);
            }
        }
    }
}
