using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Defense
{
    /// <summary>Small "HOW TO UNLOCK" / "AVAILABLE IN EVENT" panel opened by tapping a locked Tower Collection card:
    /// the source icon, the requirement and an optional GO button. Tapping outside or CLOSE hides it. Presentation
    /// only - DefenseScreenPresenter decides the text and what GO does.</summary>
    public sealed class TowerUnlockTooltipView : MonoBehaviour
    {
        [SerializeField] private GameObject _root;
        [SerializeField] private RectTransform _panel;
        [SerializeField] private Image _frame;
        [SerializeField] private TMP_Text _title;
        [SerializeField] private Image _icon;
        [SerializeField] private TMP_Text _towerName;
        [SerializeField] private TMP_Text _requirement;
        [SerializeField] private TMP_Text _detail;
        [SerializeField] private Button _goButton;
        [SerializeField] private Button _closeButton;
        [SerializeField] private Button _dimButton;

        private Action _go;
        private Tween _openTween;

        public bool IsOpen => _root != null && _root.activeSelf;

        private void Awake()
        {
            if (_goButton != null)
            {
                _goButton.onClick.AddListener(HandleGo);
            }

            if (_closeButton != null)
            {
                _closeButton.onClick.AddListener(Close);
            }

            if (_dimButton != null)
            {
                _dimButton.onClick.AddListener(Close);
            }
        }

        private void OnDestroy()
        {
            _openTween?.Kill();
        }

        /// <param name="go">Null hides the GO button.</param>
        public void Show(string title, Sprite icon, string towerName, string requirement, string detail, Color accent, Action go)
        {
            if (_root == null)
            {
                return;
            }

            _go = go;
            if (_title != null)
            {
                _title.text = title;
            }

            if (_icon != null)
            {
                _icon.sprite = icon;
                _icon.enabled = icon != null;
            }

            if (_towerName != null)
            {
                _towerName.text = towerName;
                _towerName.gameObject.SetActive(!string.IsNullOrEmpty(towerName));
            }

            if (_requirement != null)
            {
                _requirement.text = requirement;
                _requirement.color = accent;
            }

            if (_detail != null)
            {
                _detail.text = detail;
                _detail.gameObject.SetActive(!string.IsNullOrEmpty(detail));
            }

            if (_frame != null)
            {
                Color c = accent;
                c.a = _frame.color.a;
                _frame.color = c;
            }

            if (_goButton != null)
            {
                _goButton.gameObject.SetActive(go != null);
            }

            _root.SetActive(true);
            _openTween?.Kill();
            if (_panel != null)
            {
                _panel.localScale = Vector3.one * 0.85f;
                _openTween = _panel.DOScale(1f, 0.18f).SetEase(Ease.OutBack).SetUpdate(true).SetLink(gameObject);
            }
        }

        public void Close()
        {
            _openTween?.Kill();
            _go = null;
            if (_root != null)
            {
                _root.SetActive(false);
            }
        }

        private void HandleGo()
        {
            Action go = _go;
            Close();
            go?.Invoke();
        }
    }
}
