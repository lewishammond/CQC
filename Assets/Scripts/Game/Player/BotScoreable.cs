using CQC.Game.ShipDefinition;
using UnityEngine;

namespace Game.Player
{
    /// <summary>A bot's entry on the scoreboard: a name and colour, with no input or devices behind it.</summary>
    public sealed class BotScoreable : IScoreable
    {
        /// <param name="slot">The bot's place in the roster, 0 first. Stays the same from match to match.</param>
        /// <param name="ship">The ship the bot flies, or null when unknown.</param>
        public BotScoreable(string displayName, Color displayColor, int slot, IShipDefinition ship = null)
        {
            DisplayName = displayName;
            DisplayColor = displayColor;
            Slot = slot;
            Ship = ship;
        }

        public int Slot { get; }
        public IShipDefinition Ship { get; }

        public string DisplayName { get; }
        public Color DisplayColor { get; }
    }
}
