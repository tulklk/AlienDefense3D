using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Leaderboard
{
    /// <summary>LEVEL RECORD popup: level art + name, four stat cards (best score / best base HP / wins / Perfect Clears -
    /// stored independently, never presented as one run), a provenance strip (legacy / previous best / server best) and the
    /// best recorded runs as cards (real timestamps only - a back-filled record says so). Content is laid out by layout
    /// groups (nothing positioned on top of dynamic text); the window shrinks to its content and scrolls when it is long.</summary>
    public sealed class LevelHistoryPopupView : MonoBehaviour
    {
        [Serializable]
        public struct RunRow
        {
            public GameObject Root;
            public Image Background;
            public Image Medal;
            public TMP_Text Rank;
            public TMP_Text When;
            public TMP_Text Detail;
            public TMP_Text Score;
            public GameObject Perfect;
        }

        [SerializeField] private RectTransform _window;
        [SerializeField] private Button _closeButton;
        [SerializeField] private Button _backdrop;
        [SerializeField] private Image _thumbnail;
        [SerializeField] private TMP_Text _title;
        [SerializeField] private TMP_Text _summary; // legacy single-text layout (null in the V4 layout)

        [Header("V4 layout")]
        [SerializeField] private TMP_Text[] _statValues = Array.Empty<TMP_Text>(); // best score, best HP, wins, perfect clears
        [SerializeField] private GameObject _provenanceRoot;
        [SerializeField] private TMP_Text _provenance;
        [SerializeField] private RunRow[] _runRows = Array.Empty<RunRow>();
        [SerializeField] private Sprite _rowTop;
        [SerializeField] private Sprite _rowStandard;
        [SerializeField] private Sprite _medalGold;
        [SerializeField] private Sprite _medalSilver;
        [SerializeField] private Sprite _medalBronze;
        [SerializeField] private ScrollRect _scroll;
        [SerializeField] private RectTransform _content;
        [SerializeField] private float _chromeHeight = 200f;   // header + bottom margin around the scroll area
        [SerializeField] private float _minHeight = 900f;
        [SerializeField] private float _maxHeight = 1780f;

        [Header("Legacy layout")]
        [SerializeField] private TMP_Text[] _rows = Array.Empty<TMP_Text>();
        [SerializeField] private TMP_Text _empty;

        private float _popT = 1f;

        public bool IsOpen => gameObject.activeSelf;
        public int RowCount => _runRows.Length > 0 ? _runRows.Length : _rows.Length;

        private void Awake()
        {
            if (_closeButton != null) _closeButton.onClick.AddListener(Hide);
            if (_backdrop != null) _backdrop.onClick.AddListener(Hide);
        }

        public void Show(Sprite thumbnail, string title, string summary = null)
        {
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            _popT = 0f;
            if (_thumbnail != null)
            {
                _thumbnail.sprite = thumbnail;
                _thumbnail.enabled = thumbnail != null;
            }

            if (_title != null) _title.text = title;
            if (_summary != null) _summary.text = summary ?? string.Empty;
            if (_scroll != null) _scroll.verticalNormalizedPosition = 1f;
        }

        /// <summary>Best score / best base HP / wins / Perfect Clears (each value as stored - not one run).</summary>
        public void SetStats(string bestScore, string bestHp, string wins, string perfectClears)
        {
            string[] v = { bestScore, bestHp, wins, perfectClears };
            for (int i = 0; i < _statValues.Length && i < v.Length; i++)
            {
                if (_statValues[i] != null) _statValues[i].text = v[i];
            }
        }

        /// <summary>Where the record comes from (legacy back-fill, previous best, server best); null hides the strip.</summary>
        public void SetProvenance(string text)
        {
            bool show = !string.IsNullOrEmpty(text);
            if (_provenanceRoot != null) _provenanceRoot.SetActive(show);
            if (_provenance != null) _provenance.text = text ?? string.Empty;
        }

        /// <summary>One best-run card. place = 1-based order of this level's runs (medal for 1-3 only); when = date or the
        /// legacy note; detail = base HP / duration. Null <paramref name="when"/> hides the row.</summary>
        public void SetRun(int index, int place, string when, string detail, string score, bool perfect)
        {
            if (index < 0 || index >= _runRows.Length) return;
            RunRow r = _runRows[index];
            bool show = !string.IsNullOrEmpty(when);
            if (r.Root != null) r.Root.SetActive(show);
            if (!show) return;
            Sprite medal = place == 1 ? _medalGold : place == 2 ? _medalSilver : place == 3 ? _medalBronze : null;
            if (r.Medal != null)
            {
                r.Medal.sprite = medal;
                r.Medal.gameObject.SetActive(medal != null);
            }

            if (r.Rank != null)
            {
                r.Rank.text = "#" + place;
                r.Rank.gameObject.SetActive(medal == null);
            }

            if (r.Background != null && _rowTop != null && _rowStandard != null) r.Background.sprite = place == 1 ? _rowTop : _rowStandard;
            if (r.When != null) r.When.text = when;
            if (r.Detail != null) r.Detail.text = detail;
            if (r.Score != null) r.Score.text = score;
            if (r.Perfect != null) r.Perfect.SetActive(perfect);
        }

        /// <summary>Legacy layout: one text line per run; in the V4 layout a null text hides the card.</summary>
        public void SetRow(int index, string text)
        {
            if (_runRows.Length > 0)
            {
                if (string.IsNullOrEmpty(text) && index >= 0 && index < _runRows.Length && _runRows[index].Root != null) _runRows[index].Root.SetActive(false);
                return;
            }

            if (index < 0 || index >= _rows.Length || _rows[index] == null) return;
            _rows[index].gameObject.SetActive(!string.IsNullOrEmpty(text));
            _rows[index].text = text;
        }

        public void SetEmpty(string text)
        {
            if (_empty == null) return;
            _empty.gameObject.SetActive(!string.IsNullOrEmpty(text));
            _empty.text = text;
        }

        /// <summary>Window height = content (one run stays compact), capped so long histories scroll.</summary>
        public void FitToContent()
        {
            if (_window == null || _content == null) return;
            LayoutRebuilder.ForceRebuildLayoutImmediate(_content);
            float h = LayoutUtility.GetPreferredHeight(_content) + _chromeHeight;
            _window.sizeDelta = new Vector2(_window.sizeDelta.x, Mathf.Clamp(h, _minHeight, _maxHeight));
        }

        public void Hide() => gameObject.SetActive(false);

        private void Update()
        {
            if (_popT >= 1f || _window == null) return;
            _popT = Mathf.Min(1f, _popT + Time.unscaledDeltaTime / 0.2f);
            float s = 1f + 2.2f * Mathf.Pow(_popT - 1f, 3f) + 1.2f * Mathf.Pow(_popT - 1f, 2f);
            _window.localScale = Vector3.one * Mathf.LerpUnclamped(0.85f, 1f, s);
        }
    }
}
