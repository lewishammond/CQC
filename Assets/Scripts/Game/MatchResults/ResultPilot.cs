using Game.Player;
using UnityEngine;

namespace CQC.Game.MatchResults
{
    /// <summary>
    /// A pilot in a set of results. <see cref="Id"/> identifies them across a playlist: the player ID for players, a
    /// negative id from the roster slot for bots (<see cref="IdOf"/>).
    /// </summary>
    public readonly struct ResultPilot
    {
        public readonly int Id;
        public readonly string Name;
        public readonly Color Color;
        /// <summary>The pilot's ship, already loaded; null when there is none to show.</summary>
        public readonly Sprite Ship;
        /// <summary>An AI pilot rather than a player; the results mark it.</summary>
        public readonly bool IsBot;

        public ResultPilot(int id, string name, Color color, Sprite ship = null, bool isBot = false)
        {
            Id = id;
            Name = name ?? string.Empty;
            Color = color;
            Ship = ship;
            IsBot = isBot;
        }

        public static ResultPilot From(IPlayer player, Sprite ship = null)
            => new(player.PlayerID, player.PilotName, player.PlayerColor, ship);

        public static ResultPilot From(BotScoreable bot, Sprite ship = null)
            => new(IdOf(bot), bot.DisplayName, bot.DisplayColor, ship, isBot: true);

        /// <summary>
        /// The <see cref="Id"/> a scorer gets in results: the player ID, or -1 minus the roster slot for a bot. False for
        /// anything else, which has no id that lasts beyond one match.
        /// </summary>
        public static bool TryGetId(IScoreable scoreable, out int id)
        {
            switch (scoreable)
            {
                case IPlayer player:
                    id = player.PlayerID;
                    return true;
                case BotScoreable bot:
                    id = IdOf(bot);
                    return true;
                default:
                    id = 0;
                    return false;
            }
        }

        private static int IdOf(BotScoreable bot) => -1 - bot.Slot;
    }
}
