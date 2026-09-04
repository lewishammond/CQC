using UnityEngine;

namespace CQC.Game.UI.Palette
{
    /// <summary>
    /// The 35 exact swatches from superficial-35-1x.png, plus semantic UI/gameplay aliases.
    /// Use these like Unity's built-in colours: <c>image.color = Superficial35Palette.Primary;</c>
    /// </summary>
    public static class Superficial35Palette
    {
        // Warm
        public static readonly Color Petal = Rgb(205, 158, 255); // #CD9EFF
        public static readonly Color Apricot = Rgb(224, 165, 117); // #E0A575
        public static readonly Color Terracotta = Rgb(181, 113, 76); // #B5714C
        public static readonly Color Clay = Rgb(130, 82, 68); // #825244
        public static readonly Color Umber = Rgb(92, 60, 65); // #5C3C41
        public static readonly Color Wine = Rgb(133, 53, 80); // #853550
        public static readonly Color Red = Rgb(189, 72, 68); // #BD4844
        public static readonly Color Orange = Rgb(227, 119, 61); // #E3773D
        public static readonly Color Gold = Rgb(255, 188, 87); // #FFBC57
        public static readonly Color Yellow = Rgb(247, 237, 123); // #F7ED7B

        // Natural
        public static readonly Color Lime = Rgb(200, 219, 75); // #C8DB4B
        public static readonly Color Green = Rgb(122, 194, 89); // #7AC259
        public static readonly Color Olive = Rgb(105, 148, 52); // #699434
        public static readonly Color Forest = Rgb(62, 115, 48); // #3E7330
        public static readonly Color Teal = Rgb(41, 82, 78); // #29524E
        public static readonly Color Moss = Rgb(56, 66, 59); // #38423B

        // Dark and cool
        public static readonly Color Plum = Rgb(49, 40, 54); // #312836
        public static readonly Color Ink = Rgb(27, 26, 43); // #1B1A2B
        public static readonly Color Black = Rgb(9, 9, 15); // #09090F
        public static readonly Color Indigo = Rgb(50, 50, 102); // #323266
        public static readonly Color Ocean = Rgb(41, 96, 128); // #296080
        public static readonly Color Blue = Rgb(54, 120, 181); // #3678B5
        public static readonly Color Cyan = Rgb(79, 167, 184); // #4FA7B8
        public static readonly Color Mint = Rgb(131, 219, 206); // #83DBCE
        public static readonly Color Ice = Rgb(199, 224, 227); // #C7E0E3

        // Neutrals and pinks
        public static readonly Color Mist = Rgb(159, 178, 181); // #9FB2B5
        public static readonly Color Mauve = Rgb(145, 136, 145); // #918891
        public static readonly Color Gray = Rgb(117, 117, 117); // #757575
        public static readonly Color Charcoal = Rgb(87, 86, 81); // #575651
        public static readonly Color Purple = Rgb(71, 38, 77); // #47264D
        public static readonly Color Violet = Rgb(138, 69, 118); // #8A4576
        public static readonly Color Magenta = Rgb(222, 129, 172); // #DE81AC
        public static readonly Color Pink = Rgb(245, 174, 200); // #F5AEC8
        public static readonly Color Blush = Rgb(250, 227, 220); // #FAE3DC
        public static readonly Color White = Rgb(255, 255, 255); // #FFFFFF

        // Semantic targets. Keep gameplay and UI code on these names; change the mapping here to retheme.
        public static readonly Color Background = Black;
        public static readonly Color BackgroundElevated = Ink;
        public static readonly Color Surface = Plum;
        public static readonly Color SurfaceMuted = Charcoal;
        public static readonly Color Primary = Cyan;
        public static readonly Color PrimaryHighlight = Mint;
        public static readonly Color Secondary = Violet;
        public static readonly Color Accent = Gold;
        public static readonly Color Text = Ice;
        public static readonly Color TextMuted = Mist;
        public static readonly Color Success = Green;
        public static readonly Color Warning = Gold;
        public static readonly Color Danger = Red;
        public static readonly Color Link = Blue;
        public static readonly Color Disabled = Gray;
        public static readonly Color Outline = Charcoal;

        private static Color Rgb(byte red, byte green, byte blue)
        {
            return new Color32(red, green, blue, byte.MaxValue);
        }
    }
}
