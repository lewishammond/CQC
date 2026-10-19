using UnityEngine;

namespace Game.Player
{
    /// <summary>Anyone flying a ship in a match: a joined player or an AI bot.</summary>
    public interface IParticipant : IScoreable
    {
        /// <summary>Stable id: player ids for players (1..8), 1000+ for bots.</summary>
        int ParticipantId { get; }

        /// <summary>The ship this participant flies this match; null before it spawns.</summary>
        GameObject ParticipantShip { get; }

        bool IsBot { get; }
    }
}
