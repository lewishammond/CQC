using CQC.Game.Background;
using CQC.Game.UI.Palette;
using TMPro;
using UnityEngine;

namespace CQC.Game.Arena
{
    /// <summary>
    /// Every look and timing of the arena bounds: the edge painted into the sky, and the per-view "leaving arena"
    /// warning with its self-destruct countdown. Shared by every level; each level sets only its own radius and
    /// countdown length on its <see cref="ArenaBounds"/>.
    /// </summary>
    [CreateAssetMenu(fileName = "ArenaBoundsJuice", menuName = "CQC/UI/Juice/Arena Bounds", order = -890)]
    public sealed class ArenaBoundsJuice : ScriptableObject
    {
        [Header("Edge")]
        public ArenaEdgeLook edge = ArenaEdgeLook.Default;

        [Header("Warning look")]
        [Tooltip("Headline (LEAVING ARENA) and the countdown digits.")]
        public TMP_FontAsset headingFont;
        [Tooltip("The self-destruct line.")]
        public TMP_FontAsset bodyFont;
        [Tooltip("Pixel-rounded plate the menus use (9-sliced). Tinted for the headline's title plate.")]
        public Sprite plateSprite;
        public Superficial35Swatch titlePlate = Superficial35Swatch.Red;
        public Superficial35Swatch titleText = Superficial35Swatch.White;
        public Superficial35Swatch lineText = Superficial35Swatch.Ice;
        public Superficial35Swatch digit = Superficial35Swatch.White;
        [Tooltip("Digit colour for the last seconds.")]
        public Superficial35Swatch digitFinal = Superficial35Swatch.Red;
        [Min(1f), Tooltip("Headline size, in reference pixels (1080p).")]
        public float titleSize = 72f;
        [Min(1f)] public float lineSize = 36f;
        [Min(1f)] public float digitSize = 56f;
        [Tooltip("Padding around the headline inside its plate, in reference pixels.")]
        public Vector2 titlePadding = new(32f, 10f);
        [Range(0f, 1f), Tooltip("Where the warning sits in the view, from the bottom (0) to the top (1).")]
        public float viewHeight = 0.72f;
        [Tooltip("Gap between the headline plate and the self-destruct line, in reference pixels.")]
        public float lineGap = 16f;

        [Header("Warning motion")]
        [Min(0.01f)] public float partIn = 0.28f;
        [Min(0.01f)] public float partOut = 0.16f;
        [Min(0f)] public float partStagger = 0.04f;
        [Tooltip("How far parts slide up as they fade in, in reference pixels.")]
        public float partSlide = 18f;
        [Tooltip("Each second's digit rolls in and settles from this scale.")]
        [Range(1f, 1.15f)] public float digitSettleScale = 1.12f;
        [Tooltip("The last seconds settle harder, and the headline kicks with them.")]
        [Range(1f, 1.5f)] public float finalSettleScale = 1.35f;
        [Min(0.01f)] public float settleSeconds = 0.22f;
        [Min(0), Tooltip("How many of the last seconds use the final colour and settle.")]
        public int finalSeconds = 2;
    }
}
