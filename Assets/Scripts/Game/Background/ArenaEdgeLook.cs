using System;
using CQC.Game.UI.Palette;
using UnityEngine;

namespace CQC.Game.Background
{
    /// <summary>
    /// How the arena's edge is drawn over gameplay (ships, props): a pixel-snapped band of hazard tape laid just outside
    /// the radius (its inner edge is the kill line) that pulses and blooms near ships, with everything beyond it
    /// dithered towards a dark tint. Palette swatches only; presentation only.
    /// </summary>
    [Serializable]
    public struct ArenaEdgeLook
    {
        [Tooltip("The tape's stripes and borders.")]
        public Superficial35Swatch edge;
        [Tooltip("The tape's colour right next to a ship.")]
        public Superficial35Swatch edgeNearShip;
        [Tooltip("The tape's dark stripes, and what the sky outside the arena is dithered towards. Use the darkest shade of the edge's hue.")]
        public Superficial35Swatch outsideTint;
        [Range(0f, 1f), Tooltip("How much of the sky outside the arena turns to the tint, once fully faded in.")]
        public float outsideDim;
        [Min(0f), Tooltip("World units past the tape over which the outside tint fades in. 0 = full tint right at the tape.")]
        public float outsideFade;
        [Min(3f), Tooltip("Tape thickness, in art pixels.")]
        public float edgeWidthPixels;
        [Min(2f), Tooltip("Length of one stripe pair (light + dark) along the tape, in art pixels.")]
        public float stripePixels;
        [Range(0f, 1f), Tooltip("How solid the light stripes are far from every ship (dithered with the dark stripe colour).")]
        public float edgeBaseAlpha;
        [Min(0.01f), Tooltip("World units from a ship within which the tape brightens.")]
        public float proximityRange;
        [Min(1f), Tooltip("HDR multiplier on the tape right next to a ship, so it blooms. 1 = no glow.")]
        public float nearShipGlow;
        [Range(0f, 2f), Tooltip("Extra HDR brightness at the top of the tape's warning pulse. 0 = steady.")]
        public float pulse;

        public static ArenaEdgeLook Default => new()
        {
            edge = Superficial35Swatch.Red,
            edgeNearShip = Superficial35Swatch.Red,
            outsideTint = Superficial35Swatch.Wine,
            outsideDim = 0.55f,
            outsideFade = 0f,
            edgeWidthPixels = 28f,
            stripePixels = 32f,
            edgeBaseAlpha = 0.9f,
            proximityRange = 18f,
            nearShipGlow = 2.5f,
            pulse = 0.6f,
        };
    }
}
