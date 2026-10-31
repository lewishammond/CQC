using CQC.Game.UI.Palette;
using UnityEngine;

namespace CQC.Game.UI.Player.PowerUps
{
    /// <summary>
    /// Every size, colour and timing of the HUD power-up row: one small plate per running effect under the pip rail, with
    /// the effect's icon and a thin bar in its colour that drains as it runs out.
    /// </summary>
    [CreateAssetMenu(fileName = "PowerUpHudJuice", menuName = "CQC/UI/Juice/Power-Up HUD", order = -894)]
    public sealed class PowerUpHudJuice : ScriptableObject
    {
        [Header("Plate")]
        [Tooltip("9-sliced plate sprite (PixelPlate), drawn at native pixel size.")]
        public Sprite plateSprite;
        public Color plateColor = new(Superficial35Palette.Ink.r, Superficial35Palette.Ink.g, Superficial35Palette.Ink.b, 0.6f);
        [Tooltip("Plate size in reference pixels (1080p).")]
        public Vector2 plateSize = new(56f, 56f);
        [Tooltip("Space between plates, reference pixels.")]
        [Min(0f)] public float plateGap = 6f;
        [Tooltip("Space between the bottom of the pip rail and the row, reference pixels.")]
        [Min(0f)] public float railGap = 6f;

        [Header("Icon and Bar")]
        public Vector2 iconSize = new(28f, 28f);
        [Tooltip("Icon centre above the plate centre, reference pixels.")]
        public float iconOffset = 5f;
        public Vector2 barSize = new(36f, 6f);
        [Tooltip("Bar centre below the plate centre, reference pixels.")]
        public float barOffset = 17f;
        [Tooltip("The empty part of the bar.")]
        public Color barEmptyColor = Superficial35Palette.Plum;
        [Tooltip("The bar and icon are pushed this many stops into HDR so they bloom like the pip rail.")]
        [Range(0f, 3f)] public float glowStops = 0.4f;

        [Header("Running Out")]
        [Tooltip("The icon blinks for this many seconds before the effect ends.")]
        [Min(0f)] public float warnSeconds = 2f;
        [Tooltip("Blinks a second while running out.")]
        [Min(0f)] public float warnBlinkRate = 4f;
        [Range(0f, 1f)] public float warnAlpha = 0.35f;

        [Header("Motion")]
        [Tooltip("Menu entrance: fade in and rise this far, reference pixels.")]
        [Min(0f)] public float entranceRise = 18f;
        [Min(0.01f)] public float entranceTime = 0.28f;
        [Tooltip("Collecting a running effect again settles its plate from this scale.")]
        [Range(1f, 1.15f)] public float refreshSettle = 1.15f;
        [Min(0.01f)] public float settleTime = 0.25f;
        [Min(0.01f)] public float exitTime = 0.16f;
        [Tooltip("Plates slide to close the gap when one leaves, over this long.")]
        [Min(0.01f)] public float slideTime = 0.2f;
    }
}
