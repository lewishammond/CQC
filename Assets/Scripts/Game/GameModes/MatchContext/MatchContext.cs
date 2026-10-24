using System;
using CQC.Game.Utils.Singleton;

namespace CQC.Game.GameModes
{
    /// <summary>
    /// Translates between the running game and game-mode implementations.
    /// </summary>
    public sealed class MatchContext : MonoBehaviourSingleton<MatchContext, SceneScoped>
    {
        public event Action<PlayerKilledEvent> ShipKilled;

        public void RaiseShipKilled(int victimId, int killerId) =>
            ShipKilled?.Invoke(new PlayerKilledEvent(victimId, killerId));
    }
}
