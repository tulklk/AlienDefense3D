using AlienDefense.Base;
using AlienDefense.Enemies;
using AlienDefense.Waves;
using UnityEngine;

namespace AlienDefense.Core
{
    /// <summary>A level-specific gameplay mechanic living in the level scene (e.g. Level 05's current surges and
    /// pressure stations). LevelCompositionRoot hands every one listed in its Level Mechanics array the shared services
    /// once the wave system is set up - no singleton or scene search. Levels without mechanics leave the list empty.</summary>
    public interface ILevelMechanic
    {
        void Initialize(LevelMechanicContext context);
    }

    /// <summary>The services a level mechanic may use. Combat time = InvasionSeconds - Waves.BossCountdownRemaining
    /// while the invasion is spawning (the same clock as the spawn schedule and the HUD timer).</summary>
    public sealed class LevelMechanicContext
    {
        public EnemyRegistry Enemies;
        public WaveController Waves;
        public Transform Player;
        public BaseHealthService BaseHealth;
        public GameFlowController GameFlow;
        public Vector3 BasePoint;
        public float InvasionSeconds;

        /// <summary>Combat seconds of the continuous invasion so far (0 before it starts; InvasionSeconds after it).</summary>
        public float CombatElapsed
        {
            get
            {
                if (Waves == null || InvasionSeconds <= 0f)
                {
                    return 0f;
                }

                return Waves.CurrentState == WaveState.Idle || Waves.CurrentState == WaveState.Preparing
                    ? 0f
                    : Mathf.Clamp(InvasionSeconds - Waves.BossCountdownRemaining, 0f, InvasionSeconds);
            }
        }

        public bool IsPlaying => GameFlow != null && GameFlow.CurrentState == GameState.PlayingWave;
    }
}
