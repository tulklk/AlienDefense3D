using UnityEngine;

namespace AlienDefense.Combat
{
    /// <summary>Runtime state of one active status effect on one enemy: remaining duration, stacks, tick timer, the
    /// magnitude it was applied with (the definition's, unless the applier passed its own - e.g. a Bloom seed whose
    /// tick damage scales with the tower's shot) and who applied it last.</summary>
    public sealed class StatusEffectInstance
    {
        private readonly float _durationScale;
        private float _extraDuration;

        public StatusEffectDefinition Definition { get; }
        public float RemainingDuration { get; private set; }
        public int StackCount { get; private set; }
        public float TickTimer { get; private set; }

        /// <summary>Slow: speed multiplier. Burn: damage per tick per stack. Defaults to the definition's.</summary>
        public float Magnitude { get; private set; }

        /// <summary>Whoever applied (or last refreshed) this effect. Can be null.</summary>
        public GameObject Source { get; private set; }

        /// <param name="durationScale">Per-target duration multiplier (e.g. a Boss shrugging a Stun off in half the time).</param>
        public StatusEffectInstance(StatusEffectDefinition definition, float durationScale = 1f)
            : this(definition, durationScale, -1f, 0f, null)
        {
        }

        /// <param name="magnitudeOverride">Below 0 = the definition's magnitude.</param>
        /// <param name="extraDuration">Seconds added to the definition's duration (before the per-target scale).</param>
        public StatusEffectInstance(StatusEffectDefinition definition, float durationScale, float magnitudeOverride,
            float extraDuration, GameObject source)
        {
            Definition = definition;
            _durationScale = durationScale;
            _extraDuration = Mathf.Max(0f, extraDuration);
            Magnitude = magnitudeOverride >= 0f ? magnitudeOverride : definition.Magnitude;
            Source = source;
            RemainingDuration = (definition.Duration + _extraDuration) * durationScale;
            StackCount = 1;
            TickTimer = definition.TickInterval;
        }

        /// <summary>Reapplies the same definition: refreshes duration and, for StackMagnitude, grows the stack.</summary>
        public void Reapply()
        {
            RemainingDuration = (Definition.Duration + _extraDuration) * _durationScale;
            if (Definition.StackingRule == StatusStackingRule.StackMagnitude && StackCount < Definition.MaxStacks)
            {
                StackCount++;
            }
        }

        /// <summary>Reapply with the applier's own magnitude / extra time / source (the latest applier wins).</summary>
        public void Reapply(float magnitudeOverride, float extraDuration, GameObject source)
        {
            if (magnitudeOverride >= 0f)
            {
                Magnitude = magnitudeOverride;
            }

            _extraDuration = Mathf.Max(0f, extraDuration);
            if (source != null)
            {
                Source = source;
            }

            Reapply();
        }

        /// <summary>Lengthens the running effect (e.g. a Singularity field fed by kills).</summary>
        public void Extend(float seconds)
        {
            RemainingDuration += Mathf.Max(0f, seconds);
        }

        /// <summary>Advances the timers by deltaTime. Returns true once per elapsed tick interval.</summary>
        public bool Tick(float deltaTime)
        {
            RemainingDuration -= deltaTime;
            TickTimer -= deltaTime;
            if (TickTimer > 0f)
            {
                return false;
            }

            TickTimer += Definition.TickInterval;
            return true;
        }

        public bool IsExpired => RemainingDuration <= 0f;
    }
}
