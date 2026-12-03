using UnityEngine;

namespace AlienDefense.Missions
{
    /// <summary>Read model of one mission for the UI: progress clamped to the target, state, claim key.</summary>
    public readonly struct MissionStatus
    {
        public MissionDefinition Definition { get; }

        /// <summary>Raw counter value (may exceed the target).</summary>
        public long RawProgress { get; }
        public long Target { get; }
        public MissionState State { get; }
        public string ClaimKey { get; }

        /// <summary>UTC ticks of the first time this mission was seen complete; 0 when not complete.</summary>
        public long CompletedUtcTicks { get; }

        public MissionStatus(MissionDefinition definition, long rawProgress, long target, MissionState state, string claimKey, long completedUtcTicks)
        {
            Definition = definition;
            RawProgress = rawProgress < 0 ? 0 : rawProgress;
            Target = target < 1 ? 1 : target;
            State = state;
            ClaimKey = claimKey;
            CompletedUtcTicks = completedUtcTicks;
        }

        public bool IsValid => Definition != null;

        /// <summary>Progress shown to the player, never above the target ("50/50", not "80/50").</summary>
        public long ShownProgress => RawProgress > Target ? Target : RawProgress;

        public float Progress01 => Mathf.Clamp01((float)ShownProgress / Target);
    }

    /// <summary>Read model of one milestone chest.</summary>
    public readonly struct MilestoneStatus
    {
        public MissionMilestone Milestone { get; }
        public int Points { get; }
        public MissionState State { get; }
        public string ClaimKey { get; }

        public MilestoneStatus(MissionMilestone milestone, int points, MissionState state, string claimKey)
        {
            Milestone = milestone;
            Points = points;
            State = state;
            ClaimKey = claimKey;
        }
    }

    public enum MissionClaimResult
    {
        Success = 0,
        NotFound = 1,
        NotReady = 2,
        AlreadyClaimed = 3,
        InvalidReward = 4,
        Unavailable = 5
    }
}
