using UnityEngine;

namespace AlienDefense.LiveOps
{
    /// <summary>Ticks the level's GameModeRuntime in scaled time (pause and x2 speed behave like the campaign). Added at runtime
    /// to the LevelCompositionRoot object only for mode battles; campaign levels never have one.</summary>
    public sealed class GameModeTicker : MonoBehaviour
    {
        private GameModeRuntime _runtime;

        public void Bind(GameModeRuntime runtime) => _runtime = runtime;

        private void Update()
        {
            _runtime?.Tick(Time.deltaTime);
        }
    }
}
