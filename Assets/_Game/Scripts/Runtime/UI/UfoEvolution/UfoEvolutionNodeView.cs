using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.UfoEvolution
{
    /// <summary>One stage in the evolution tree (icon, name, state badge, selection frame, red dot). Built by
    /// AlienDefense/Meta/3. Setup UFO Evolution; colours are picked by UfoEvolutionPanelPresenter.</summary>
    public sealed class UfoEvolutionNodeView : MonoBehaviour
    {
        [SerializeField]
        private Button _button;

        [SerializeField]
        private Image _background;

        [SerializeField]
        private Image _icon;

        [SerializeField]
        private TMP_Text _name;

        [SerializeField]
        private TMP_Text _badge;

        [SerializeField]
        private GameObject _selection;

        [SerializeField]
        private GameObject _dot;

        public event Action Clicked;

        private void Awake()
        {
            if (_button != null)
            {
                _button.onClick.AddListener(() => Clicked?.Invoke());
            }
        }

        public void Set(Sprite icon, string name, string badge, Color background, Color badgeColor, bool dimIcon, bool selected, bool dot)
        {
            if (_icon != null)
            {
                _icon.sprite = icon;
                _icon.enabled = icon != null;
                _icon.color = dimIcon ? new Color(0.55f, 0.58f, 0.64f, 1f) : Color.white;
            }

            if (_name != null)
            {
                _name.text = name;
            }

            if (_badge != null)
            {
                _badge.text = badge;
                _badge.color = badgeColor;
            }

            if (_background != null)
            {
                _background.color = background;
            }

            if (_selection != null)
            {
                _selection.SetActive(selected);
            }

            if (_dot != null)
            {
                _dot.SetActive(dot);
            }
        }

        public void SetVisible(bool visible)
        {
            gameObject.SetActive(visible);
        }
    }
}
