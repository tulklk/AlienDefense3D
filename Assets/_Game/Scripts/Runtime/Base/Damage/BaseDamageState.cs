namespace AlienDefense.Base.Damage
{
    /// <summary>Visual damage state of the defended base, from its real health (never from the animated HUD bar).</summary>
    public enum BaseDamageState
    {
        Normal = 0,           // 30 % .. 100 % (exactly 30 % is still normal)
        Critical = 1,         // below 30 %
        Severe = 2,           // 15 % or lower
        NearDestruction = 3,  // 5 % or lower, above 0
        Destroyed = 4,        // 0
    }

    /// <summary>Pure threshold logic (unit tested). Works on normalised health, so any max health / upgrade works.</summary>
    public static class BaseDamageStates
    {
        public const float DefaultCritical = 0.30f;
        public const float DefaultSevere = 0.15f;
        public const float DefaultNearDestruction = 0.05f;

        public static float Normalized(int current, int max) => max > 0 ? UnityEngine.Mathf.Clamp01((float)current / max) : 0f;

        /// <summary>HP &lt;= 0 Destroyed; &lt;= nearDestruction NearDestruction; &lt;= severe Severe; &lt; critical Critical; else Normal.</summary>
        public static BaseDamageState Evaluate(int current, int max, float critical = DefaultCritical, float severe = DefaultSevere,
            float nearDestruction = DefaultNearDestruction)
        {
            if (current <= 0 || max <= 0) return BaseDamageState.Destroyed;
            // integer comparisons first: exactly 30 % of an integer max stays Normal without float rounding surprises
            if ((long)current * 10000L <= (long)max * (long)UnityEngine.Mathf.Round(nearDestruction * 10000f)) return BaseDamageState.NearDestruction;
            if ((long)current * 10000L <= (long)max * (long)UnityEngine.Mathf.Round(severe * 10000f)) return BaseDamageState.Severe;
            if ((long)current * 10000L < (long)max * (long)UnityEngine.Mathf.Round(critical * 10000f)) return BaseDamageState.Critical;
            return BaseDamageState.Normal;
        }

        /// <summary>Same rules on a normalised value (Editor preview).</summary>
        public static BaseDamageState Evaluate(float normalized, float critical = DefaultCritical, float severe = DefaultSevere,
            float nearDestruction = DefaultNearDestruction)
        {
            if (normalized <= 0f) return BaseDamageState.Destroyed;
            if (normalized <= nearDestruction) return BaseDamageState.NearDestruction;
            if (normalized <= severe) return BaseDamageState.Severe;
            if (normalized < critical) return BaseDamageState.Critical;
            return BaseDamageState.Normal;
        }
    }
}
