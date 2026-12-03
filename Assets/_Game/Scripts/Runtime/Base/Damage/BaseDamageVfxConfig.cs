using System;
using UnityEngine;

namespace AlienDefense.Base.Damage
{
    /// <summary>One damage state's look. Multipliers scale the rates / sizes baked into the particle prefabs.</summary>
    [Serializable]
    public sealed class BaseDamageStateProfile
    {
        [Tooltip("Burning sites switched on (in the order of the anchor list).")]
        [Min(0)] public int FireSites;
        [Min(0f)] public float FireRate = 1f;
        [Min(0f)] public float FireSize = 1f;
        [Min(0f)] public float SmokeRate = 1f;
        [Min(0f)] public float SmokeSize = 1f;
        [Range(0f, 1f)] public float SmokeAlpha = 0.7f;
        [Min(0f)] public float EmberRate = 1f;
        [Tooltip("Seconds between electrical failures (min, max). 0 = none.")]
        public Vector2 SparkInterval = new Vector2(0f, 0f);
        [Range(0f, 1f)] public float ShieldInstability;
        [Range(0f, 1f)] public float EmergencyLights;
        [Range(0f, 1f)] public float Vignette;
        [Range(0f, 1f)] public float FireAudio;
    }

    /// <summary>Data for the dynamic base damage VFX (thresholds, per-state look, quality, warning). Created by
    /// AlienDefense/VFX/Build Base Damage VFX; nothing here touches gameplay.</summary>
    [CreateAssetMenu(menuName = "AlienDefense/VFX/Base Damage VFX Config", fileName = "BaseDamageVfxConfig")]
    public sealed class BaseDamageVfxConfig : ScriptableObject
    {
        [HideInInspector, Tooltip("Builder defaults version this asset was written with (older = refreshed by the builder).")]
        public int TuningVersion;

        [Header("Thresholds (normalised health)")]
        [Range(0f, 1f)] public float CriticalHealthThreshold = BaseDamageStates.DefaultCritical;
        [Range(0f, 1f)] public float SevereHealthThreshold = BaseDamageStates.DefaultSevere;
        [Range(0f, 1f)] public float NearDestructionThreshold = BaseDamageStates.DefaultNearDestruction;

        [Header("States: Normal, Critical, Severe, NearDestruction (Destroyed reuses NearDestruction)")]
        public BaseDamageStateProfile Normal = new BaseDamageStateProfile();
        public BaseDamageStateProfile Critical = new BaseDamageStateProfile();
        public BaseDamageStateProfile Severe = new BaseDamageStateProfile();
        public BaseDamageStateProfile NearDestruction = new BaseDamageStateProfile();

        [Header("Transitions")]
        [Min(0.05f)] public float TransitionSeconds = 1.2f;

        [Header("Quality (particle rate multiplier and extra sites removed)")]
        [Min(0f)] public float LowQualityRate = 0.55f;
        [Min(0f)] public float MediumQualityRate = 0.8f;
        [Min(0f)] public float HighQualityRate = 1f;
        [Tooltip("Quality index at or below which the Low preset is used (matches BaseHeadquartersView).")]
        public int LowQualityMaxIndex = 1;
        [Tooltip("Quality index at or below which the Medium preset is used.")]
        public int MediumQualityMaxIndex = 2;
        [Min(0)] public int LowQualitySitesRemoved = 1;

        [Header("Warning")]
        public string CriticalMessage = "BASE CRITICALLY DAMAGED!";
        public string NearDestructionMessage = "BASE NEAR DESTRUCTION!";
        [Min(0f)] public float WarningCooldown = 8f;
        [Min(0.2f)] public float WarningSeconds = 2.2f;

        [Header("Audio")]
        public AudioClip FireLoop;
        [Range(0f, 1f)] public float FireLoopVolume = 0.35f;
        [Min(0.05f)] public float AudioFadeSeconds = 0.8f;

        public BaseDamageStateProfile Profile(BaseDamageState state)
        {
            switch (state)
            {
                case BaseDamageState.Critical: return Critical;
                case BaseDamageState.Severe: return Severe;
                case BaseDamageState.NearDestruction:
                case BaseDamageState.Destroyed: return NearDestruction;
                default: return Normal;
            }
        }

        public BaseDamageState Evaluate(int current, int max) =>
            BaseDamageStates.Evaluate(current, max, CriticalHealthThreshold, SevereHealthThreshold, NearDestructionThreshold);

        public BaseDamageState Evaluate(float normalized) =>
            BaseDamageStates.Evaluate(normalized, CriticalHealthThreshold, SevereHealthThreshold, NearDestructionThreshold);

        public float QualityRate(int qualityIndex) =>
            qualityIndex <= LowQualityMaxIndex ? LowQualityRate : qualityIndex <= MediumQualityMaxIndex ? MediumQualityRate : HighQualityRate;

        public int SitesRemoved(int qualityIndex) => qualityIndex <= LowQualityMaxIndex ? LowQualitySitesRemoved : 0;
    }
}
