using CQC.Game.UI.Palette;
using UnityEngine;

namespace Game.Player
{
    /// <summary>Default colour for each player slot (Superficial35 swatches), used for menus, HUD and ships.</summary>
    public static class PlayerColors
    {
        private static readonly Color[] s_Defaults = {
            Superficial35Palette.Blue,
            Superficial35Palette.Red,
            Superficial35Palette.Green,
            Superficial35Palette.Gold,
        };

        /// <summary>The default colour for <paramref name="playerID"/> (1-based); wraps past the last slot.</summary>
        public static Color ForId(int playerID)
        {
            int index = Mathf.Max(0, playerID - 1) % s_Defaults.Length;
            return s_Defaults[index];
        }
    }
}
