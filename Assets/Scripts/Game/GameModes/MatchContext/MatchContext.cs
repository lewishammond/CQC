using System;
using System.Collections.Generic;
using CQC.Game.Utils.Singleton;
using Game.Player;

namespace CQC.Game.GameModes
{
    /// <summary>
    /// Translates between the running game and game-mode implementations.
    /// </summary>
    public sealed class MatchContext : MonoBehaviourSingleton<MatchContext, SceneScoped>
    {
        private readonly Dictionary<int, IScoreable> m_Scoreables = new();

        public event Action<PlayerKilledEvent> ShipKilled;

        public void RaiseShipKilled(int victimId, int killerId) =>
            ShipKilled?.Invoke(new PlayerKilledEvent(victimId, killerId));

        /// <summary>
        /// Says who scores for ship <paramref name="shipId"/>: a player, a bot, a team member's entry. Rules look scorers
        /// up here, so any ship that can kill or die can score once it is registered.
        /// </summary>
        public void RegisterScoreable(int shipId, IScoreable scoreable) => m_Scoreables[shipId] = scoreable;

        public bool HasScoreable(int shipId) => m_Scoreables.ContainsKey(shipId);

        public bool TryGetScoreable(int shipId, out IScoreable scoreable) => m_Scoreables.TryGetValue(shipId, out scoreable);

        /// <summary>Every registered scorer, players and bots alike. One scorer can be registered for several ships.</summary>
        public IEnumerable<IScoreable> Scoreables => m_Scoreables.Values;
    }
}
