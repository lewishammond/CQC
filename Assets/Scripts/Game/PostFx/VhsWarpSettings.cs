using System;
using UnityEngine;

namespace CQC.Game.PostFx
{
    /// <summary>How a <see cref="VhsWarpEffect"/> looks at full weight. Every value scales down with the weight.</summary>
    [Serializable]
    public struct VhsWarpSettings
    {
        [Header("Lens Warp (Panini)")]
        [Tooltip("How wide the virtual lens is. 0 is flat, 1 is a very wide lens that bends the picture hard.")]
        [Range(0f, 1f)] public float Warp;
        [Tooltip("Panini curve: 0 bends lines like a normal wide lens, 1 rolls the sides around a cylinder.")]
        [Range(0f, 1f)] public float Curve;
        [Tooltip("How much the warp breathes in and out.")]
        [Range(0f, 1f)] public float WarpPulse;
        [Tooltip("Breaths per second.")]
        [Range(0f, 4f)] public float WarpPulseSpeed;

        [Header("VHS")]
        [Tooltip("Red and blue pulled apart sideways, like a worn tape.")]
        [Range(0f, 1f)] public float ColourBleed;
        [Tooltip("Darkness of the scan lines.")]
        [Range(0f, 1f)] public float Scanlines;
        [Tooltip("Scan lines from top to bottom of the view.")]
        [Range(50f, 600f)] public float ScanlineCount;
        [Tooltip("Sideways wobble of single lines.")]
        [Range(0f, 1f)] public float LineWobble;
        [Tooltip("Strength of the tracking band that rolls up the screen.")]
        [Range(0f, 1f)] public float TrackingBand;
        [Tooltip("Static grain.")]
        [Range(0f, 1f)] public float Static;
        [Tooltip("0 keeps the colours, 1 is black and white.")]
        [Range(0f, 1f)] public float Desaturate;
        [Tooltip("Darkening towards the edges of the view.")]
        [Range(0f, 1f)] public float Vignette;

        public static VhsWarpSettings Default => new()
        {
            Warp = 0.15f,
            Curve = 0.5f,
            WarpPulse = 0f,
            WarpPulseSpeed = 0.5f,
            ColourBleed = 0.3f,
            Scanlines = 0.2f,
            ScanlineCount = 240f,
            LineWobble = 0.15f,
            TrackingBand = 0.3f,
            Static = 0.12f,
            Desaturate = 0.3f,
            Vignette = 0.35f,
        };
    }
}
