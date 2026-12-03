using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.BaseBuilding
{
    /// <summary>"[icon] Central Building Lvl 3     X  [Go]" - one requirement. Green tick when met, red cross when
    /// not, and a Go button only for gates the player can travel to fix.</summary>
    public sealed class BaseRequirementRowView : MonoBehaviour
    {
        [SerializeField]
        private Image _icon;

        [SerializeField]
        private TMP_Text _label;

        [SerializeField]
        private GameObject _check;

        [SerializeField]
        private GameObject _cross;

        [SerializeField]
        private Button _goButton;

        [SerializeField]
        private Color _satisfiedColor = new Color(0.13f, 0.2f, 0.3f, 1f);

        [SerializeField]
        [Tooltip("Colour of the part of the label that is still missing, e.g. \"Lvl 3\".")]
        private Color _missingColor = new Color(0.9f, 0.15f, 0.15f, 1f);

        [Header("Premium V2 (optional)")]
        [SerializeField]
        [Tooltip("Title line (building / material name). When set, the detailed Bind is used.")]
        private TMP_Text _title;

        [SerializeField]
        [Tooltip("\"Requires Level 2\" under the title.")]
        private TMP_Text _detail;

        [SerializeField]
        [Tooltip("\"0 / 10\" on the right of countable requirements.")]
        private TMP_Text _amount;

        [SerializeField]
        private GameObject _progressRoot;

        [SerializeField]
        private Image _progressFill;

        [SerializeField]
        [Tooltip("Icon tile behind the icon; hidden with the icon.")]
        private GameObject _iconTile;

        [SerializeField]
        private Color _metColor = new Color(0.45f, 1f, 0.5f, 1f);

        [SerializeField]
        [Tooltip("x of the tick / cross when the row has a GO button beside it, and when it has none (0 = untouched).")]
        private float _markXWithGo;

        [SerializeField]
        private float _markXAlone;

        private System.Action _go;

        private void Awake()
        {
            if (_goButton != null)
            {
                _goButton.onClick.AddListener(HandleGo);
            }
        }

        private void OnDestroy()
        {
            if (_goButton != null)
            {
                _goButton.onClick.RemoveListener(HandleGo);
            }
        }

        public void Bind(Sprite icon, string label, bool satisfied, System.Action go)
        {
            _go = go;

            if (_icon != null)
            {
                _icon.sprite = icon;
                _icon.gameObject.SetActive(icon != null);
            }

            if (_label != null)
            {
                _label.text = label;
                _label.color = satisfied ? _satisfiedColor : _missingColor;
            }

            if (_check != null)
            {
                _check.SetActive(satisfied);
            }

            if (_cross != null)
            {
                _cross.SetActive(!satisfied);
            }

            if (_goButton != null)
            {
                _goButton.gameObject.SetActive(!satisfied && go != null);
            }
        }

        /// <summary>Premium row: title, red / green detail, optional amount + bar. Falls back to the one-line Bind when
        /// the row has no title field (old layout).</summary>
        public void Bind(Sprite icon, string title, string detail, string amount, float progress01, bool satisfied, System.Action go)
        {
            if (_title == null)
            {
                string line = !string.IsNullOrEmpty(amount) ? amount : (!string.IsNullOrEmpty(detail) ? title + "  " + detail : title);
                Bind(icon, line, satisfied, go);
                return;
            }

            _go = go;
            if (_icon != null)
            {
                _icon.sprite = icon;
                _icon.gameObject.SetActive(icon != null);
            }

            if (_iconTile != null)
            {
                _iconTile.SetActive(icon != null);
            }

            _title.text = title;
            Color state = satisfied ? _metColor : _missingColor;
            if (_detail != null)
            {
                _detail.gameObject.SetActive(!string.IsNullOrEmpty(detail));
                _detail.text = detail;
                _detail.color = state;
            }

            if (_amount != null)
            {
                _amount.gameObject.SetActive(!string.IsNullOrEmpty(amount));
                _amount.text = amount;
                _amount.color = state;
            }

            if (_progressRoot != null)
            {
                _progressRoot.SetActive(progress01 >= 0f);
            }

            if (_progressFill != null && progress01 >= 0f)
            {
                _progressFill.fillAmount = Mathf.Clamp01(progress01);
                _progressFill.color = satisfied ? _metColor : new Color(1f, 0.72f, 0.3f, 1f);
            }

            if (_label != null)
            {
                _label.gameObject.SetActive(false);
            }

            if (_check != null)
            {
                _check.SetActive(satisfied);
            }

            if (_cross != null)
            {
                _cross.SetActive(!satisfied);
            }

            bool showGo = !satisfied && go != null;
            if (_goButton != null)
            {
                _goButton.gameObject.SetActive(showGo);
            }

            if (_markXAlone != 0f || _markXWithGo != 0f)
            {
                float x = showGo ? _markXWithGo : _markXAlone;
                MoveX(_check, x);
                MoveX(_cross, x);
            }
        }

        private static void MoveX(GameObject mark, float x)
        {
            if (mark != null && mark.transform is RectTransform rt)
            {
                rt.anchoredPosition = new Vector2(x, rt.anchoredPosition.y);
            }
        }

        private void HandleGo()
        {
            _go?.Invoke();
        }
    }
}
