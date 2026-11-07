using CQC.Game.UI.InputGlyphs;
using TMPro;
using UnityEngine;

namespace CQC.Game.UI.DisconnectPause
{
    /// <summary>Look and motion of the controller-disconnected pause. Loaded by Addressables address <see cref="Address"/>.</summary>
    [CreateAssetMenu(menuName = "CQC/UI/Disconnect Pause Juice", fileName = "DisconnectPauseJuice")]
    public sealed class DisconnectPauseJuice : ScriptableObject
    {
        public const string Address = "DisconnectPauseJuice";

        [Header("Assets")]
        [Tooltip("Title font (Oxanium SemiBold).")]
        public TMP_FontAsset headingFont;
        [Tooltip("Hint font (Oxanium Medium).")]
        public TMP_FontAsset bodyFont;
        [Tooltip("9-sliced pixel plate for the title (PixelPlate).")]
        public Sprite plateSprite;
        [Tooltip("Glyphs for the Continue button (Start / Enter) in the hint.")]
        public InputGlyphCatalog glyphCatalog;

        [Header("Layout (1080p reference pixels)")]
        [Min(0f)] public float titleSize = 96f;
        [Tooltip("Space between the title text and the edge of its plate.")]
        public Vector2 titlePadding = new(40f, 10f);
        [Tooltip("Title plate centre height from screen centre.")]
        public float titleY = 280f;
        [Min(0f)] public float hintSize = 36f;
        [Tooltip("Hint line height from screen centre.")]
        public float hintY = -320f;

        [Header("Pilot rows")]
        [Tooltip("Centre height of the pilot row stack.")]
        public float rowsY = -10f;
        public Vector2 rowSize = new(720f, 72f);
        [Min(0f)] public float rowGap = 12f;
        [Min(0f)] public float rowTextSize = 40f;
        [Range(0f, 1f)] public float rowPlateAlpha = 0.85f;

        [Header("Dim")]
        [Range(0f, 1f)] public float dimAlpha = 0.8f;
        [Tooltip("Dim swatch: the deep shade of the Cyan context colour. Must be a Superficial35 swatch.")]
        public Color dimTint = new(41f / 255f, 82f / 255f, 78f / 255f); // Teal

        [Header("Motion")]
        [Tooltip("Entrance: fade + slide up this far.")]
        public float slideIn = 18f;
        [Min(0f)] public float partIn = 0.28f;
        [Min(0f)] public float stagger = 0.04f;
        [Min(0f)] public float partOut = 0.16f;
        [Tooltip("The title plate settles from this scale (OutBack lock).")]
        [Min(1f)] public float titleSettleFrom = 1.15f;
        [Tooltip("Seconds before Start / Enter can dismiss, so a held button does not skip the screen.")]
        [Min(0f)] public float acceptGrace = 0.5f;
    }
}
