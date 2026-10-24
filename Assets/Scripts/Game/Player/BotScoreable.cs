using UnityEngine;

namespace Game.Player
{
    /// <summary>A bot's entry on the scoreboard: a name and colour, with no input or devices behind it.</summary>
    public sealed class BotScoreable : IScoreable
    {
        public BotScoreable(string displayName, Color displayColor)
        {
            DisplayName = displayName;
            DisplayColor = displayColor;
        }

        public string DisplayName { get; }
        public Color DisplayColor { get; }
    }
}
