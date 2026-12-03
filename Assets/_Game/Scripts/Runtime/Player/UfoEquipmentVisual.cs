using System;
using System.Collections.Generic;
using AlienDefense.Meta;
using DG.Tweening;
using UnityEngine;

namespace AlienDefense.Player
{
    /// <summary>Shows the player's equipped pieces on a UFO model: one visual-only part per EquipmentSlotType, on that
    /// slot's socket. Data-driven - the part, its fine offset and rarity variants come from EquipmentDefinition, the
    /// position from the socket - so a new piece needs no code: create the definition, pick the Slot, assign Visual
    /// Prefab.
    ///
    /// The SAME component is on the in-level UFO (UFO_Player, applied once at level start by LevelCompositionRoot) and
    /// on the menu preview copy (UFO_ProfilePreview, applied by the Inventory screen whenever InventoryService.Changed
    /// fires). Sockets belong to the UFO model (an "EquipmentSockets" child of the model root), so every saucer
    /// carries its own and parts follow its scale / evolution growth.
    ///
    /// Apply only touches slots whose part changed (no Destroy/Instantiate when nothing changed); no Update, no
    /// polling. Spawned parts are stripped of colliders / rigidbodies and take the socket's layer (the preview layer
    /// on the menu copy, so the preview camera sees them). A piece without a visual is logged once and simply shows
    /// nothing - equipping never fails because of art.</summary>
    [DisallowMultipleComponent]
    public sealed class UfoEquipmentVisual : MonoBehaviour
    {
        [Serializable]
        public struct Socket
        {
            public EquipmentSlotType Slot;
            public Transform Transform;
        }

        /// <summary>One worn piece: what to show and at which rarity (rarity can pick a variant part).</summary>
        public readonly struct Piece
        {
            public readonly EquipmentDefinition Definition;
            public readonly MetaItemRarity Rarity;

            public Piece(EquipmentDefinition definition, MetaItemRarity rarity)
            {
                Definition = definition;
                Rarity = rarity;
            }
        }

        [SerializeField]
        [Tooltip("Where each slot's part is mounted (children of the model's EquipmentSockets).")]
        private Socket[] _sockets = Array.Empty<Socket>();

        [SerializeField]
        [Tooltip("Parts scale in from 85% when they appear (the menu preview). Off in level: they are there from the start.")]
        private bool _animateChanges;

        [SerializeField]
        [Tooltip("Editor only: draw the sockets (Controls cyan, Seat yellow, Core red, Cargo orange, AntiGravity purple, Engine green).")]
        private bool _showSockets;

        private readonly Dictionary<EquipmentSlotType, GameObject> _spawned = new Dictionary<EquipmentSlotType, GameObject>();
        private readonly Dictionary<EquipmentSlotType, GameObject> _spawnedFrom = new Dictionary<EquipmentSlotType, GameObject>();
        private readonly Dictionary<EquipmentSlotType, EquipmentDefinition> _spawnedFor = new Dictionary<EquipmentSlotType, EquipmentDefinition>();
        private readonly List<Piece> _scratch = new List<Piece>(8);
        private static readonly HashSet<string> WarnedMissing = new HashSet<string>();
        private static readonly EquipmentSlotType[] AllSlots = (EquipmentSlotType[])Enum.GetValues(typeof(EquipmentSlotType));

        /// <summary>Raised after parts were added or removed (occlusion fade / preview framing re-read renderers).</summary>
        public event Action VisualChanged;

        public IReadOnlyList<Socket> Sockets => _sockets;

        public void SetSockets(Socket[] sockets)
        {
            _sockets = sockets ?? Array.Empty<Socket>();
        }

        public Transform GetSocket(EquipmentSlotType slot)
        {
            for (int i = 0; i < _sockets.Length; i++)
            {
                if (_sockets[i].Slot == slot)
                {
                    return _sockets[i].Transform;
                }
            }

            return null;
        }

        /// <summary>The currently spawned part of a slot (null = nothing shown).</summary>
        public GameObject GetPart(EquipmentSlotType slot) => _spawned.TryGetValue(slot, out GameObject part) ? part : null;

        /// <summary>Shows exactly what <paramref name="inventory"/> has equipped (one piece per slot).</summary>
        public bool ApplyFrom(InventoryService inventory)
        {
            _scratch.Clear();
            if (inventory != null && inventory.IsReady)
            {
                for (int i = 0; i < AllSlots.Length; i++)
                {
                    EquipmentEntry entry = inventory.GetEquippedInSlot(AllSlots[i]);
                    if (entry.Exists)
                    {
                        _scratch.Add(new Piece(entry.Definition, entry.Rarity));
                    }
                }
            }

            return Apply(_scratch);
        }

        /// <summary>Shows these pieces; every slot not in the list is cleared. Returns true when anything changed.</summary>
        public bool Apply(IReadOnlyList<Piece> pieces)
        {
            bool changed = false;
            for (int s = 0; s < AllSlots.Length; s++)
            {
                EquipmentSlotType slot = AllSlots[s];
                EquipmentDefinition wanted = null;
                MetaItemRarity rarity = MetaItemRarity.Common;
                for (int i = 0; i < pieces.Count; i++)
                {
                    if (pieces[i].Definition != null && pieces[i].Definition.Slot == slot)
                    {
                        wanted = pieces[i].Definition;
                        rarity = pieces[i].Rarity;
                        break;
                    }
                }

                changed |= ApplySlot(slot, wanted, rarity);
            }

            if (changed)
            {
                VisualChanged?.Invoke();
            }

            return changed;
        }

        /// <summary>Removes every part.</summary>
        public void Clear()
        {
            bool changed = false;
            for (int s = 0; s < AllSlots.Length; s++)
            {
                changed |= ApplySlot(AllSlots[s], null, MetaItemRarity.Common);
            }

            if (changed)
            {
                VisualChanged?.Invoke();
            }
        }

        private bool ApplySlot(EquipmentSlotType slot, EquipmentDefinition definition, MetaItemRarity rarity)
        {
            GameObject prefab = definition != null ? definition.GetVisualPrefab(rarity) : null;
            _spawnedFrom.TryGetValue(slot, out GameObject currentPrefab);
            _spawnedFor.TryGetValue(slot, out EquipmentDefinition currentDefinition);
            bool hasPart = _spawned.TryGetValue(slot, out GameObject current) && current != null;
            if (hasPart && currentPrefab == prefab && currentDefinition == definition)
            {
                return false; // same part already on: nothing to do
            }

            if (!hasPart && prefab == null)
            {
                if (definition != null)
                {
                    WarnMissing(definition, slot, rarity);
                }

                _spawnedFor[slot] = definition;
                return false;
            }

            if (hasPart)
            {
                current.SetActive(false); // Destroy lands at frame end: hide the old part now
                Destroy(current);
            }

            _spawned.Remove(slot);
            _spawnedFrom.Remove(slot);
            _spawnedFor[slot] = definition;

            if (prefab == null)
            {
                WarnMissing(definition, slot, rarity);
                return hasPart;
            }

            Transform socket = GetSocket(slot);
            if (socket == null)
            {
                Debug.LogWarning($"[EquipmentVisual] {name} has no socket for {slot}; '{definition.Id}' not shown.", this);
                return hasPart;
            }

            GameObject part = Instantiate(prefab, socket, false);
            part.name = "EQ_" + definition.Id;
            Transform t = part.transform;
            t.localPosition = definition.VisualOffset;
            t.localRotation = Quaternion.Euler(definition.VisualEulerOffset);
            t.localScale = definition.VisualScale;
            MakeVisualOnly(part, socket.gameObject.layer);
            _spawned[slot] = part;
            _spawnedFrom[slot] = prefab;

            if (_animateChanges && isActiveAndEnabled)
            {
                Vector3 target = t.localScale;
                t.localScale = target * 0.85f;
                t.DOScale(target, 0.18f).SetEase(Ease.OutBack).SetUpdate(true).SetLink(part);
            }

            return true;
        }

        private static void WarnMissing(EquipmentDefinition definition, EquipmentSlotType slot, MetaItemRarity rarity)
        {
            if (definition != null && WarnedMissing.Add(definition.Id + "/" + rarity))
            {
                Debug.LogWarning($"[EquipmentVisual] Missing visual prefab: Item = {definition.Id}, Slot = {slot}, Rarity = {rarity}. " +
                    "Assign Visual Prefab on its EquipmentDefinition (AlienDefense/Inventory/Validate Equipment Visuals lists them all).");
            }
        }

        /// <summary>Cosmetic only: no physics or gameplay on a part, and the socket's layer throughout.</summary>
        private static void MakeVisualOnly(GameObject part, int layer)
        {
            foreach (Collider collider in part.GetComponentsInChildren<Collider>(true))
            {
                Destroy(collider);
            }

            foreach (Rigidbody body in part.GetComponentsInChildren<Rigidbody>(true))
            {
                Destroy(body);
            }

            foreach (Transform t in part.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.layer = layer;
            }

            foreach (Renderer renderer in part.GetComponentsInChildren<Renderer>(true))
            {
                renderer.enabled = true;
            }
        }

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            if (!_showSockets || _sockets == null)
            {
                return;
            }

            for (int i = 0; i < _sockets.Length; i++)
            {
                Transform socket = _sockets[i].Transform;
                if (socket == null)
                {
                    continue;
                }

                Gizmos.color = SocketColour(_sockets[i].Slot);
                float size = 0.12f * socket.lossyScale.x;
                Gizmos.DrawWireSphere(socket.position, size);
                Gizmos.DrawLine(socket.position, socket.position + socket.forward * size * 2.5f); // the part's front
                UnityEditor.Handles.Label(socket.position + Vector3.up * size * 1.5f, _sockets[i].Slot.ToString());
            }
        }

        private static Color SocketColour(EquipmentSlotType slot)
        {
            switch (slot)
            {
                case EquipmentSlotType.Controls: return Color.cyan;
                case EquipmentSlotType.Seat: return Color.yellow;
                case EquipmentSlotType.Core: return Color.red;
                case EquipmentSlotType.CargoBay: return new Color(1f, 0.55f, 0f);
                case EquipmentSlotType.AntiGravity: return new Color(0.65f, 0.3f, 1f);
                default: return Color.green;
            }
        }
#endif
    }
}
