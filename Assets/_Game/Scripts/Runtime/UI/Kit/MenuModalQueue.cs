using System.Collections.Generic;
using UnityEngine;

namespace AlienDefense.UI.Kit
{
    /// <summary>One modal at a time for the main menu: a popup asks the queue to open; if another popup is already
    /// showing it waits (FIFO, no duplicates) and opens when the current one closes. A popup that is closed by the
    /// player is never re-queued automatically. Lives on the menu canvas; popups get it through their serialized
    /// MenuModal reference (no singleton, no lookup).</summary>
    public sealed class MenuModalQueue : MonoBehaviour
    {
        private readonly List<MenuModal> _pending = new List<MenuModal>();
        private MenuModal _current;

        public MenuModal Current => _current;

        /// <summary>Presentation hooks (popup open / close sounds).</summary>
        public event System.Action<MenuModal> Opened;
        public event System.Action<MenuModal> Closed;

        public bool HasOpenModal => _current != null && _current.gameObject.activeInHierarchy;

        public void Request(MenuModal modal)
        {
            if (modal == null || modal == _current)
            {
                return;
            }

            if (!HasOpenModal)
            {
                Open(modal);
                return;
            }

            if (!_pending.Contains(modal))
            {
                _pending.Add(modal);
            }
        }

        public void Cancel(MenuModal modal)
        {
            _pending.Remove(modal);
        }

        /// <summary>Called by MenuModal.OnDisable.</summary>
        public void NotifyClosed(MenuModal modal)
        {
            _pending.Remove(modal);
            if (modal != _current)
            {
                return;
            }

            _current = null;
            Closed?.Invoke(modal);
            while (_pending.Count > 0)
            {
                MenuModal next = _pending[0];
                _pending.RemoveAt(0);
                if (next != null)
                {
                    Open(next);
                    return;
                }
            }
        }

        private void Open(MenuModal modal)
        {
            _current = modal;
            modal.gameObject.SetActive(true);
            Opened?.Invoke(modal);
        }
    }
}
