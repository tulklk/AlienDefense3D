using System;
using System.Collections.Generic;
using AlienDefense.UI.MainMenu;
using AlienDefense.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AlienDefense.UI
{
    /// <summary>The "damage leaders" podium shared by the pause, victory and defeat panels: up to three sources on
    /// gold / silver / bronze pedestals, the damage under each. First place stands in the middle, second on the left,
    /// third on the right; with two sources the pair is centred (second left, first right), with one it stands alone.
    /// With nothing dealt yet the podium hides and the empty label ("No statistics yet") shows instead.
    ///
    /// A view only: it prints the entries it is given.</summary>
    public sealed class DamageLeadersView : MonoBehaviour
    {
        /// <summary>One pedestal. Slot 0 is the gold (first place) one, 1 silver, 2 bronze.</summary>
        [Serializable]
        public struct Slot
        {
            public RectTransform Root;
            public Image Icon;
            public TMP_Text ValueText;
        }

        [SerializeField]
        private Slot[] _slots = new Slot[0];

        [SerializeField, Min(0f)]
        [Tooltip("Horizontal distance between neighbouring pedestals (canvas units).")]
        private float _spacing = 240f;

        [SerializeField]
        [Tooltip("Optional. Shown while no source has dealt damage.")]
        private GameObject _emptyLabel;

        [SerializeField]
        [Tooltip("Optional. Icon for a source that has none of its own (the UFO and its skills).")]
        private Sprite _fallbackIcon;

        public int SlotCount => _slots.Length;

        /// <summary>How many pedestals the last Show put on screen.</summary>
        public int ShownCount { get; private set; }

        /// <summary>The pedestal's root, for the panels' reveal animation. Null when out of range.</summary>
        public RectTransform GetSlotRoot(int index)
        {
            return index >= 0 && index < _slots.Length ? _slots[index].Root : null;
        }

        /// <summary>Prints the top entries (they must already be sorted, biggest first).</summary>
        public void Show(IReadOnlyList<DamageResultEntry> entries)
        {
            int count = Mathf.Min(entries != null ? entries.Count : 0, _slots.Length);
            ShownCount = count;

            for (int i = 0; i < _slots.Length; i++)
            {
                Slot slot = _slots[i];
                bool used = i < count;
                if (slot.Root != null)
                {
                    slot.Root.gameObject.SetActive(used);
                }

                if (!used)
                {
                    continue;
                }

                DamageResultEntry entry = entries[i];
                if (slot.ValueText != null)
                {
                    slot.ValueText.text = FormatDamage(entry.Damage);
                }

                if (slot.Icon != null)
                {
                    Sprite sprite = entry.Icon != null ? entry.Icon : _fallbackIcon;
                    slot.Icon.sprite = sprite;
                    slot.Icon.enabled = sprite != null;
                }

                if (slot.Root != null)
                {
                    Vector2 position = slot.Root.anchoredPosition;
                    position.x = SlotX(i, count) * _spacing;
                    slot.Root.anchoredPosition = position;
                }
            }

            if (_emptyLabel != null)
            {
                _emptyLabel.SetActive(count == 0);
            }
        }

        /// <summary>Podium order in units of the spacing: 3 -> second -1, first 0, third +1; 2 -> second -0.5,
        /// first +0.5; 1 -> first 0.</summary>
        public static float SlotX(int slot, int count)
        {
            if (count >= 3)
            {
                return slot == 0 ? 0f : slot == 1 ? -1f : 1f;
            }

            if (count == 2)
            {
                return slot == 0 ? 0.5f : -0.5f;
            }

            return 0f;
        }

        public static string FormatDamage(float damage)
        {
            return CurrencyFormatter.Format((long)Math.Round(Math.Max(0f, damage)));
        }
    }
}
