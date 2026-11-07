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
        private readonly Dictionary<int, ITeam> m_TeamsByShip = new();
        private readonly List<ITeam> m_Teams = new();

        public event Action<PlayerKilledEvent> ShipKilled;

        /// <summary>Raised after every death once the game mode has decided whether and when the ship comes back.</summary>
        public event Action<ShipDeathResolvedEvent> ShipDeathResolved;

        /// <summary>Raised with the ship's id when a dead ship is back in play.</summary>
        public event Action<int> ShipRespawned;

        /// <summary>Raised when a ship leaves the arena bounds and starts its self-destruct countdown, and again when that
        /// countdown stops (it flew back in, died or left play).</summary>
        public event Action<ShipOutOfBoundsEvent> ShipOutOfBoundsChanged;

        /// <summary>Raised when a ship brings the other team's flag home and scores (Capture the Flag).</summary>
        public event Action<FlagCapturedEvent> FlagCaptured;

        public void RaiseFlagCaptured(FlagCapturedEvent captured) => FlagCaptured?.Invoke(captured);

        /// <summary>Raised when a flag is taken, dropped or returned (Capture the Flag).</summary>
        public event Action<FlagStatusEvent> FlagStatusChanged;

        public void RaiseFlagStatusChanged(FlagStatusEvent status) => FlagStatusChanged?.Invoke(status);

        /// <summary>Raised when a hill is activated, goes live, is captured, contested, emptied or moves (King of the Hill).</summary>
        public event Action<HillStatusEvent> HillStatusChanged;

        public void RaiseHillStatusChanged(HillStatusEvent status) => HillStatusChanged?.Invoke(status);

        /// <summary>Raised every physics step a scorer holds a hill alone, once per ship inside; score only
        /// <see cref="HillHeldEvent.IsLead"/> events (King of the Hill).</summary>
        public event Action<HillHeldEvent> HillHeld;

        public void RaiseHillHeld(HillHeldEvent held) => HillHeld?.Invoke(held);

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

        /// <summary>Puts ship <paramref name="shipId"/> on <paramref name="team"/>. Team modes only; rules credit the team
        /// instead of the pilot when the ship has one.</summary>
        public void RegisterTeam(int shipId, ITeam team)
        {
            m_TeamsByShip[shipId] = team;
            if (!m_Teams.Contains(team))
                m_Teams.Add(team);
        }

        public bool TryGetTeam(int shipId, out ITeam team) => m_TeamsByShip.TryGetValue(shipId, out team);

        /// <summary>Whether both ships are on the same team. Always false outside team modes.</summary>
        public bool AreTeammates(int shipA, int shipB) =>
            TryGetTeam(shipA, out var a) && TryGetTeam(shipB, out var b) && a == b;

        /// <summary>The match's teams in order (A then B); empty outside team modes.</summary>
        public IReadOnlyList<ITeam> Teams => m_Teams;

        /// <summary>Who a score for ship <paramref name="shipId"/> goes to: its team in team modes, otherwise its pilot.</summary>
        public bool TryGetScorer(int shipId, out IScoreable scorer)
        {
            if (TryGetTeam(shipId, out var team))
            {
                scorer = team;
                return true;
            }
            return TryGetScoreable(shipId, out scorer);
        }
    }
}
