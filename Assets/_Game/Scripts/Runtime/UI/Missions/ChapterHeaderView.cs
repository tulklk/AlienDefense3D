using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Missions
{
    /// <summary>Campaign chapter header: level thumbnail, "CHAPTER 01", title + theme, progress bar "2/4", claimable
    /// badge, CHAPTER MASTERED stamp and an expand arrow. Tapping toggles the chapter's mission cards.</summary>
    public sealed class ChapterHeaderView : MonoBehaviour
    {
        [SerializeField] private Button _button;
        [SerializeField] private Image _background;
        [SerializeField] private Image _thumbnail;
        [SerializeField] private TMP_Text _number;
        [SerializeField] private TMP_Text _title;
        [SerializeField] private TMP_Text _theme;
        [SerializeField] private RectTransform _progressFill;
        [SerializeField] private TMP_Text _progressText;
        [SerializeField] private GameObject _readyBadge;
        [SerializeField] private TMP_Text _readyCount;
        [SerializeField] private GameObject _masteredStamp;
        [SerializeField] private GameObject _lockOverlay;
        [SerializeField] private RectTransform _arrow;
        [SerializeField] private GameObject _currentTag;
        [SerializeField] private Sprite _plateNormal;
        [SerializeField] private Sprite _plateMastered;

        private string _levelId;
        private float _arrowTarget;

        public event Action<string> Toggled;
        public string LevelId => _levelId;

        private void Awake()
        {
            if (_button != null) _button.onClick.AddListener(() => { if (!string.IsNullOrEmpty(_levelId)) Toggled?.Invoke(_levelId); });
        }

        public void Bind(string levelId, int number, string title, string theme, Sprite thumbnail, int claimed, int total, int ready,
            bool locked, bool expanded, bool current, string progressLabel)
        {
            _levelId = levelId;
            bool mastered = total > 0 && claimed >= total;
            if (_number != null) _number.text = "CHAPTER " + number.ToString("00");
            if (_title != null) _title.text = title;
            if (_theme != null) _theme.text = theme;
            if (_thumbnail != null)
            {
                _thumbnail.sprite = thumbnail;
                _thumbnail.enabled = thumbnail != null;
                _thumbnail.color = locked ? new Color(0.4f, 0.45f, 0.55f, 1f) : Color.white;
            }

            if (_progressFill != null) _progressFill.anchorMax = new Vector2(total > 0 ? Mathf.Clamp01((float)claimed / total) : 0f, 1f);
            if (_progressText != null) _progressText.text = progressLabel;
            if (_readyBadge != null) _readyBadge.SetActive(ready > 0);
            if (_readyCount != null) _readyCount.text = ready.ToString();
            if (_masteredStamp != null) _masteredStamp.SetActive(mastered);
            if (_lockOverlay != null) _lockOverlay.SetActive(locked);
            if (_currentTag != null) _currentTag.SetActive(current && !mastered);
            if (_background != null && _plateNormal != null) _background.sprite = mastered && _plateMastered != null ? _plateMastered : _plateNormal;
            _arrowTarget = expanded ? -90f : 0f;
            if (_arrow != null) _arrow.localRotation = Quaternion.Euler(0f, 0f, _arrowTarget);
        }
    }
}
