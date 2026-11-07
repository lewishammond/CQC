using CQC.Game.Settings;
using CQC.Game.UI.Palette;
using CQC.Settings;
using UnityEngine;

namespace Game.Player
{
    /// <summary>
    /// Default colour for each player slot (Superficial35 swatches), used for menus, HUD and ships. The Colour-blind
    /// setting (Accessibility tab) swaps in a set whose colours stay apart for that kind of colour blindness.
    /// </summary>
    public static class PlayerColors
    {
        [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
        private static readonly Color[] s_Defaults = {
            Superficial35Palette.Blue,
            Superficial35Palette.Red,
            Superficial35Palette.Green,
            Superficial35Palette.Gold,
        };

        // Red and green read alike: blue / orange / light cyan / yellow differ in hue and brightness.
        [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
        private static readonly Color[] s_RedGreen = {
            Superficial35Palette.Blue,
            Superficial35Palette.Orange,
            Superficial35Palette.Mint,
            Superficial35Palette.Yellow,
        };

        // Blue and yellow read alike: red / cyan / white / violet.
        [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
        private static readonly Color[] s_BlueYellow = {
            Superficial35Palette.Red,
            Superficial35Palette.Cyan,
            Superficial35Palette.White,
            Superficial35Palette.Violet,
        };

        /// <summary>The colour for <paramref name="playerID"/> (1-based) in the current set; wraps past the last slot.</summary>
        public static Color ForId(int playerID)
        {
            var set = SetFor(AccessibilitySettings.ColourBlind);
            return set[Mathf.Max(0, playerID - 1) % set.Length];
        }

        private static Color[] SetFor(ColourBlindSetting mode) => mode switch {
            ColourBlindSetting.Protanopia or ColourBlindSetting.Deuteranopia => s_RedGreen,
            ColourBlindSetting.Tritanopia => s_BlueYellow,
            _ => s_Defaults,
        };

        // The settings menu previews each set beside the Colour-blind mode value.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterPreview() =>
            SettingSwatches.Register(nameof(GameSettings.ColourBlind), (value, into) => into.AddRange(SetFor((ColourBlindSetting)value)));
    }
}
