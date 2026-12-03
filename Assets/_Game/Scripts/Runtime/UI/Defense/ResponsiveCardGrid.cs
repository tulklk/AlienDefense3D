using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.Defense
{
    /// <summary>Keeps the Tower Collection grid readable on any portrait screen: 4 columns while a card can stay at
    /// least MinCardWidth wide, otherwise 3; cell width fills the row with even spacing and the height follows the
    /// card aspect. Runs only when the grid's size changes (no Update).</summary>
    [RequireComponent(typeof(GridLayoutGroup))]
    public sealed class ResponsiveCardGrid : MonoBehaviour
    {
        [SerializeField, Min(2)] private int _maxColumns = 4;
        [SerializeField, Min(1)] private int _minColumns = 3;
        [SerializeField, Min(80f)] private float _minCardWidth = 200f;

        [SerializeField, Range(0.5f, 1f)]
        [Tooltip("Card width / height.")]
        private float _aspect = 0.73f;

        private GridLayoutGroup _grid;
        private float _lastWidth = -1f;

        private void OnEnable()
        {
            Apply();
        }

        private void OnRectTransformDimensionsChange()
        {
            Apply();
        }

        public void Apply()
        {
            if (_grid == null)
            {
                _grid = GetComponent<GridLayoutGroup>();
            }

            float width = ((RectTransform)transform).rect.width;
            if (_grid == null || width <= 1f || Mathf.Approximately(width, _lastWidth))
            {
                return;
            }

            _lastWidth = width;
            float inner = width - _grid.padding.left - _grid.padding.right;
            int columns = _maxColumns;
            while (columns > _minColumns && (inner - _grid.spacing.x * (columns - 1)) / columns < _minCardWidth)
            {
                columns--;
            }

            float cell = Mathf.Floor((inner - _grid.spacing.x * (columns - 1)) / columns);
            _grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            _grid.constraintCount = columns;
            _grid.cellSize = new Vector2(cell, Mathf.Round(cell / _aspect));
        }
    }
}
