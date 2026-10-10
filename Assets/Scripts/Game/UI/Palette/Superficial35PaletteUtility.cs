using UnityEngine;

namespace CQC.Game.UI.Palette
{
    /// <summary>Lookups across the Superficial35 swatches.</summary>
    public static class Superficial35PaletteUtility
    {
        /// <summary>Every swatch, once each.</summary>
        public static readonly Color[] All = {
            Superficial35Palette.Petal, Superficial35Palette.Apricot, Superficial35Palette.Terracotta,
            Superficial35Palette.Clay, Superficial35Palette.Umber, Superficial35Palette.Wine,
            Superficial35Palette.Red, Superficial35Palette.Orange, Superficial35Palette.Gold,
            Superficial35Palette.Yellow, Superficial35Palette.Lime, Superficial35Palette.Green,
            Superficial35Palette.Olive, Superficial35Palette.Forest, Superficial35Palette.Teal,
            Superficial35Palette.Moss, Superficial35Palette.Plum, Superficial35Palette.Ink,
            Superficial35Palette.Black, Superficial35Palette.Indigo, Superficial35Palette.Ocean,
            Superficial35Palette.Blue, Superficial35Palette.Cyan, Superficial35Palette.Mint,
            Superficial35Palette.Ice, Superficial35Palette.Mist, Superficial35Palette.Mauve,
            Superficial35Palette.Gray, Superficial35Palette.Charcoal, Superficial35Palette.Purple,
            Superficial35Palette.Violet, Superficial35Palette.Magenta, Superficial35Palette.Pink,
            Superficial35Palette.Blush, Superficial35Palette.White,
        };

        /// <summary>The colour of a named swatch.</summary>
        public static Color Get(Superficial35Swatch swatch)
        {
            return All[(int)swatch];
        }

        /// <summary>The swatch closest to <paramref name="color"/> (luma-weighted RGB), keeping its alpha.</summary>
        public static Color Nearest(Color color)
        {
            float best = float.MaxValue;
            Color pick = color;
            foreach (var swatch in All) {
                float dr = swatch.r - color.r, dg = swatch.g - color.g, db = swatch.b - color.b;
                float distance = dr * dr * 0.3f + dg * dg * 0.59f + db * db * 0.11f;
                if (distance < best) {
                    best = distance;
                    pick = swatch;
                }
            }
            pick.a = color.a;
            return pick;
        }
    }
}
