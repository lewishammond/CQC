using Game.Player;
using UnityEngine;

namespace CQC.Game.MatchResults
{
    /// <summary>A pilot in a set of results. <see cref="Id"/> (the player ID) identifies them across a playlist.</summary>
    public readonly struct ResultPilot
    {
        public readonly int Id;
        public readonly string Name;
        public readonly Color Color;
        /// <summary>The pilot's ship, already loaded; null when there is none to show.</summary>
        public readonly Sprite Ship;

        public ResultPilot(int id, string name, Color color, Sprite ship = null)
        {
            Id = id;
            Name = name ?? string.Empty;
            Color = color;
            Ship = ship;
        }

        public static ResultPilot From(IPlayer player, Sprite ship = null)
            => new(player.PlayerID, player.PilotName, player.PlayerColor, ship);
    }
}
