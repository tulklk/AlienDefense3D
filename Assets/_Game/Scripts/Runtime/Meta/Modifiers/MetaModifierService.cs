using System;
using System.Collections.Generic;
using UnityEngine;

namespace AlienDefense.Meta.Modifiers
{
    /// <summary>Combines every permanent modifier source into one number per stat. Values are recomputed lazily when
    /// a source reports a change, and read at level start / reward time - never per frame.
    ///
    /// Final multiplier = (1 + min(sum PercentAdd, cap)) x product(1 + PercentMultiply).</summary>
    public sealed class MetaModifierService
    {
        private readonly List<IMetaModifierSource> _sources = new List<IMetaModifierSource>(4);
        private readonly List<StatModifier> _buffer = new List<StatModifier>(32);
        private readonly Dictionary<MetaStat, float> _caps = new Dictionary<MetaStat, float>();
        private readonly Dictionary<MetaStat, float> _percentAdd = new Dictionary<MetaStat, float>();
        private readonly Dictionary<MetaStat, float> _percentMul = new Dictionary<MetaStat, float>();
        private readonly Dictionary<MetaStat, float> _flat = new Dictionary<MetaStat, float>();
        private bool _dirty = true;

        /// <summary>Raised after any source changed (UI refreshes its numbers).</summary>
        public event Action Changed;

        public MetaModifierService(IReadOnlyList<StatCap> caps)
        {
            if (caps == null)
            {
                return;
            }

            for (int i = 0; i < caps.Count; i++)
            {
                _caps[caps[i].Stat] = Mathf.Max(0f, caps[i].MaxPercentBonus);
            }
        }

        public void AddSource(IMetaModifierSource source)
        {
            if (source == null || _sources.Contains(source))
            {
                return;
            }

            _sources.Add(source);
            source.ModifiersChanged += HandleSourceChanged;
            _dirty = true;
        }

        /// <summary>1 = no bonus. 1.12 = +12%.</summary>
        public float GetMultiplier(MetaStat stat)
        {
            Rebuild();
            float add = _percentAdd.TryGetValue(stat, out float a) ? a : 0f;
            if (_caps.TryGetValue(stat, out float cap))
            {
                add = Mathf.Min(add, cap);
            }

            float mul = _percentMul.TryGetValue(stat, out float m) ? m : 1f;
            return Mathf.Max(0f, (1f + add) * mul);
        }

        /// <summary>The bonus as a fraction (multiplier - 1): 0.12 = +12%.</summary>
        public float GetBonus(MetaStat stat) => GetMultiplier(stat) - 1f;

        public float GetFlat(MetaStat stat)
        {
            Rebuild();
            return _flat.TryGetValue(stat, out float f) ? f : 0f;
        }

        public float GetCap(MetaStat stat) => _caps.TryGetValue(stat, out float cap) ? cap : float.PositiveInfinity;

        private void HandleSourceChanged()
        {
            _dirty = true;
            Changed?.Invoke();
        }

        private void Rebuild()
        {
            if (!_dirty)
            {
                return;
            }

            _dirty = false;
            _percentAdd.Clear();
            _percentMul.Clear();
            _flat.Clear();
            _buffer.Clear();
            for (int i = 0; i < _sources.Count; i++)
            {
                _sources[i].CollectModifiers(_buffer);
            }

            for (int i = 0; i < _buffer.Count; i++)
            {
                StatModifier modifier = _buffer[i];
                switch (modifier.Op)
                {
                    case ModifierOp.Flat:
                        _flat[modifier.Stat] = (_flat.TryGetValue(modifier.Stat, out float f) ? f : 0f) + modifier.Value;
                        break;
                    case ModifierOp.PercentAdd:
                        _percentAdd[modifier.Stat] = (_percentAdd.TryGetValue(modifier.Stat, out float a) ? a : 0f) + modifier.Value;
                        break;
                    case ModifierOp.PercentMultiply:
                        _percentMul[modifier.Stat] = (_percentMul.TryGetValue(modifier.Stat, out float m) ? m : 1f) * (1f + modifier.Value);
                        break;
                }
            }
        }
    }
}
