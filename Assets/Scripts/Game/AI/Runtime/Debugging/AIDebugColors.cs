using CQC.Game.UI.Palette;
using UnityEngine;

namespace CQC.Game.AI
{
    /// <summary>Colours for AI gizmos and the AI Debugger, all from the project palette.</summary>
    public static class AIDebugColors
    {
        public static Color Sight => Superficial35Palette.Mist;
        public static Color Proximity => Superficial35Palette.Mauve;
        public static Color Enemy => Superficial35Palette.Red;
        public static Color Ally => Superficial35Palette.Green;
        public static Color Remembered => Superficial35Palette.Orange;
        public static Color Desired => Superficial35Palette.Cyan;
        public static Color Steered => Superficial35Palette.Mint;
        public static Color Aim => Superficial35Palette.Gold;
        public static Color Firing => Superficial35Palette.Yellow;
        public static Color LeadPoint => Superficial35Palette.Apricot;
        public static Color Blocked => Superficial35Palette.Wine;
        public static Color Clear => Superficial35Palette.Moss;
        public static Color Point => Superficial35Palette.Petal;

        public static Color ForChannel(BotChannel channel) => channel switch {
            BotChannel.Targeting => Superficial35Palette.Red,
            BotChannel.Movement => Superficial35Palette.Cyan,
            BotChannel.Weapons => Superficial35Palette.Gold,
            _ => Superficial35Palette.Magenta,
        };

        public static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }
    }
}
