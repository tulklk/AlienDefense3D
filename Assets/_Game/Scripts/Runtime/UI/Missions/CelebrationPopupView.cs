using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Missions
{
    /// <summary>Short celebration card ("CHAPTER MASTERED!", Legendary honor): badge pops in over rotating rays with
    /// a few pooled sparkles, title + summary, CONTINUE. Display only - it never grants anything. Tap / Back closes.</summary>
    public sealed class CelebrationPopupView : MonoBehaviour
    {
        [SerializeField] private RectTransform _window;
        [SerializeField] private Button _continueButton;
        [SerializeField] private Button _backdrop;
        [SerializeField] private TMP_Text _title;
        [SerializeField] private TMP_Text _summary;
        [SerializeField] private Image _badge;
        [SerializeField] private Image _emblem;
        [SerializeField] private RectTransform _rays;
        [SerializeField] private RectTransform[] _sparkles = Array.Empty<RectTransform>();

        private float _t;

        public bool IsOpen => gameObject.activeSelf;

        private void Awake()
        {
            if (_continueButton != null) _continueButton.onClick.AddListener(Hide);
            if (_backdrop != null) _backdrop.onClick.AddListener(Hide);
        }

        public void Show(string title, string summary, Sprite badge, Sprite emblem)
        {
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            _t = 0f;
            if (_title != null) _title.text = title;
            if (_summary != null) _summary.text = summary;
            if (_badge != null)
            {
                _badge.sprite = badge;
                _badge.enabled = badge != null;
            }

            if (_emblem != null)
            {
                _emblem.sprite = emblem;
                _emblem.enabled = emblem != null;
            }
        }

        public void Hide() => gameObject.SetActive(false);

        private void Update()
        {
            _t += Time.unscaledDeltaTime;
            if (_rays != null) _rays.localRotation = Quaternion.Euler(0f, 0f, _t * 18f);
            if (_window != null)
            {
                float p = Mathf.Clamp01(_t / 0.35f);
                float s = 1f + 2.2f * Mathf.Pow(p - 1f, 3f) + 1.2f * Mathf.Pow(p - 1f, 2f);
                _window.localScale = Vector3.one * Mathf.LerpUnclamped(0.6f, 1f, s);
            }

            for (int i = 0; i < _sparkles.Length; i++)
            {
                if (_sparkles[i] == null) continue;
                float a = i * Mathf.PI * 2f / _sparkles.Length + _t * 0.8f;
                float r = 150f + 18f * Mathf.Sin(_t * 3f + i);
                _sparkles[i].anchoredPosition = new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
                _sparkles[i].localScale = Vector3.one * (0.6f + 0.4f * Mathf.Abs(Mathf.Sin(_t * 2.5f + i)));
            }
        }
    }
}
