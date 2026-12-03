using System;
using AlienDefense.UI.Kit;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI.MainMenu
{
    /// <summary>Deals hub popup: a grid of DealTileView (order = DealsHubPresenter.Tile) and a close button. Opens
    /// through the menu modal queue.</summary>
    public sealed class DealsHubPanelView : MonoBehaviour
    {
        [SerializeField]
        private MenuModal _modal;

        [SerializeField]
        private Button _closeButton;

        [SerializeField]
        private DealTileView[] _tiles = Array.Empty<DealTileView>();

        public event Action CloseClicked;

        public bool IsOpen => gameObject.activeSelf;

        public DealTileView GetTile(int index) => index >= 0 && index < _tiles.Length ? _tiles[index] : null;

        public int TileCount => _tiles.Length;

        private void Awake()
        {
            if (_closeButton != null)
            {
                _closeButton.onClick.AddListener(() => CloseClicked?.Invoke());
            }
        }

        public void Show()
        {
            if (_modal != null) _modal.RequestOpen();
            else gameObject.SetActive(true);
        }

        public void Hide()
        {
            if (_modal != null) _modal.Close();
            else gameObject.SetActive(false);
        }
    }
}
