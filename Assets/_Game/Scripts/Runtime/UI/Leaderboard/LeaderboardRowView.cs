using System;
using AlienDefense.Leaderboards;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Leaderboard
{
    /// <summary>One ranking row: rank (medal for the top three), avatar, name + detail line, score, badge and rank
    /// change. Its card sprite depends on the rank band (gold / silver / bronze / 4-10 / 11+) and on whether it is the
    /// current player. Reused by the recycled list - Bind fully overwrites the previous row.</summary>
    public sealed class LeaderboardRowView : MonoBehaviour
    {
        [SerializeField] private Button _button;
        [SerializeField] private Image _background;
        [SerializeField] private TMP_Text _rankText;
        [SerializeField] private Image _medal;
        [SerializeField] private Image _avatar;
        [SerializeField] private TMP_Text _name;
        [SerializeField] private TMP_Text _detail;
        [SerializeField] private TMP_Text _score;
        [SerializeField] private Image _badge;
        [SerializeField] private TMP_Text _rankChange;
        [SerializeField] private TMP_Text _extra;
        [SerializeField] private GameObject _newTag;

        [Tooltip("Phase 3 avatar frame overlay (optional).")]
        [SerializeField] private Image _frame;

        [Header("Styles")]
        [SerializeField] private Sprite _rowGold;
        [SerializeField] private Sprite _rowSilver;
        [SerializeField] private Sprite _rowBronze;
        [SerializeField] private Sprite _rowTop10;
        [SerializeField] private Sprite _rowStandard;
        [SerializeField] private Sprite _rowCurrent;
        [SerializeField] private Sprite _medalGold;
        [SerializeField] private Sprite _medalSilver;
        [SerializeField] private Sprite _medalBronze;

        private int _index = -1;
        private float _nameRestY = float.NaN;

        public event Action<int> Clicked;

        public int BoundIndex => _index;

        private void Awake()
        {
            if (_button != null) _button.onClick.AddListener(() => Clicked?.Invoke(_index));
        }

        /// <summary>Equipped avatar frame of a social ranking row; null hides it.</summary>
        public void SetFrame(Sprite frame)
        {
            if (_frame == null) return;
            _frame.sprite = frame;
            _frame.enabled = frame != null;
        }

        /// <summary>Third line (previous best / improvement / last achieved) and the NEW RECORD tag; optional.</summary>
        public void SetExtra(string text, bool isNew)
        {
            if (_extra != null)
            {
                _extra.gameObject.SetActive(!string.IsNullOrEmpty(text));
                _extra.text = text;
            }

            if (_newTag != null) _newTag.SetActive(isNew);
        }

        public void Bind(int index, LeaderboardEntry entry, Sprite avatar, string name, string detail, Sprite badge, bool highlightCurrent)
        {
            _index = index;
            int rank = entry != null ? entry.Rank : 0;
            if (_rankText != null)
            {
                _rankText.text = rank > 0 ? rank.ToString() : "-";
                _rankText.gameObject.SetActive(rank > 3 || rank <= 0);
            }

            if (_medal != null)
            {
                Sprite medal = rank == 1 ? _medalGold : rank == 2 ? _medalSilver : rank == 3 ? _medalBronze : null;
                _medal.sprite = medal;
                _medal.gameObject.SetActive(medal != null);
            }

            if (_background != null)
            {
                Sprite bg = highlightCurrent && entry != null && entry.IsCurrentPlayer && entry.Kind == LeaderboardEntryKind.Player ? _rowCurrent
                    : rank == 1 ? _rowGold : rank == 2 ? _rowSilver : rank == 3 ? _rowBronze : rank >= 4 && rank <= 10 ? _rowTop10 : _rowStandard;
                if (bg != null) _background.sprite = bg;
            }

            if (_avatar != null)
            {
                _avatar.sprite = avatar;
                _avatar.enabled = avatar != null;
            }

            if (_name != null)
            {
                _name.text = name;
                // No second line (global / season rows): the name sits on the row's centre line instead of its upper half.
                Vector2 p = _name.rectTransform.anchoredPosition;
                if (float.IsNaN(_nameRestY)) _nameRestY = p.y;
                _name.rectTransform.anchoredPosition = new Vector2(p.x, string.IsNullOrEmpty(detail) ? 0f : _nameRestY);
            }

            if (_detail != null) _detail.text = detail;
            if (_score != null) _score.text = entry != null ? entry.Score.ToString("N0") : "-";
            if (_badge != null)
            {
                _badge.sprite = badge;
                _badge.gameObject.SetActive(badge != null);
            }

            if (_rankChange != null)
            {
                int change = entry != null ? entry.RankChange : 0;
                _rankChange.gameObject.SetActive(change != 0);
                _rankChange.text = change > 0 ? "+" + change : change.ToString();
                _rankChange.color = change > 0 ? new Color(0.5f, 1f, 0.5f) : new Color(1f, 0.5f, 0.45f);
            }
        }
    }
}
