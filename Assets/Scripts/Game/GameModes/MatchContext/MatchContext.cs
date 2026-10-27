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

        /// <summary>Raised after every death once the game mode has decided whether and when the ship comes back.</summary>
        public event Action<ShipDeathResolvedEvent> ShipDeathResolved;

        /// <summary>Raised with the ship's id when a dead ship is back in play.</summary>
        public event Action<int> ShipRespawned;

        /// <summary>Raised when a ship leaves the arena bounds and starts its self-destruct countdown, and again when that
        /// countdown stops (it flew back in, died or left play).</summary>
        public event Action<ShipOutOfBoundsEvent> ShipOutOfBoundsChanged;

        public void RaiseShipKilled(int victimId, int killerId) =>
            ShipKilled?.Invoke(new PlayerKilledEvent(victimId, killerId));

        public void RaiseShipDeathResolved(ShipDeathResolvedEvent resolved) => ShipDeathResolved?.Invoke(resolved);

        public void RaiseShipRespawned(int shipId) => ShipRespawned?.Invoke(shipId);

        public void RaiseShipOutOfBounds(ShipOutOfBoundsEvent change) => ShipOutOfBoundsChanged?.Invoke(change);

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
