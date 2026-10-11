using System;
using CQC.Game.Utils.Singleton;

namespace CQC.Game.GameModes
{
    /// <summary>
    /// Translates between the running game and game-mode implementations.
    /// </summary>
    public sealed class MatchContext : MonoBehaviourSingleton<MatchContext, SceneScoped>
    {
        public event Action<PlayerKilledEvent> PlayerKilled;

        public void RaisePlayerKilled(int victimId, int killerId) =>
            PlayerKilled?.Invoke(new PlayerKilledEvent(victimId, killerId));
    }
}
