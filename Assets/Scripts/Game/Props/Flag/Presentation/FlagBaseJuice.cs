using CQC.Game.UI.Palette;
using UnityEngine;

namespace CQC.Game.Props.CTF.Presentation
{
    /// <summary>Every tunable of the flag base pad's look. Shared by all bases; edit the asset in Assets/Data/CTF.</summary>
    [CreateAssetMenu(menuName = "CQC/CTF/Flag Base Juice", fileName = "FlagBaseJuice")]
    public sealed class FlagBaseJuice : ScriptableObject
    {
        [Header("Rim (dark frame round the base, like the power-up buoys)")]
        [Range(0f, 0.2f), Tooltip("Rim thickness as a fraction of the capture radius.")]
        public float rimThickness = 0.035f;
        [Range(0f, 1f)] public float rimAlpha = 0.9f;
        [Tooltip("Rim colour (a dark swatch).")]
        public Superficial35Swatch rimColour = Superficial35Swatch.Ink;

        [Header("Capture ring (team-colour dashes just inside the rim)")]
        [Tooltip("Ring thickness as a fraction of the capture radius.")]
        [Range(0.005f, 0.2f)] public float ringThickness = 0.02f;
        [Tooltip("How many dashes make up the capture ring.")]
        [Min(4)] public int ringDashes = 16;
        [Range(0.05f, 0.95f), Tooltip("How much of each dash step is gap.")]
        public float ringDashGap = 0.5f;
        [Tooltip("Ring brightness while the team's flag is home (HDR multiplier; above 1 blooms).")]
        public float ringGlow = 1.2f;
        [Tooltip("How fast the dashed ring turns, in turns per second.")]
        public float ringSpin = 0.02f;
        [Range(0f, 1f), Tooltip("How much the ring breathes in and out. 0 = steady.")]
        public float ringBreath = 0.2f;
        [Tooltip("Seconds per breath.")]
        public float ringBreathTime = 2.4f;

        [Header("Inner ring (faint, just inside the capture ring)")]
        [Range(0.5f, 1f), Tooltip("Inner ring radius as a fraction of the capture radius.")]
        public float innerRadius = 0.9f;
        [Range(0.002f, 0.1f), Tooltip("Inner ring thickness as a fraction of the capture radius.")]
        public float innerThickness = 0.006f;
        [Range(0f, 1f)] public float innerAlpha = 0.35f;

        [Header("Floor (darkens the background to the team's deepest shade so the zone reads)")]
        [Range(0f, 1f), Tooltip("Floor alpha at the edge of the base.")]
        public float fillEdgeAlpha = 0.55f;
        [Range(0f, 1f), Tooltip("Floor alpha in the middle of the base.")]
        public float fillCentreAlpha = 0.3f;
        [Range(0f, 1f), Tooltip("How dark the floor shade is: the team colour times this, snapped to the nearest swatch.")]
        public float fillShade = 0.25f;

        [Header("Ripples (rings drawing inward while the flag is home: 'bring it here')")]
        [Tooltip("Seconds between ripples. 0 turns them off.")]
        public float rippleInterval = 1.4f;
        [Tooltip("Seconds one ripple takes to travel inward.")]
        public float rippleDuration = 1.2f;
        [Range(0f, 1f), Tooltip("Where the ripple ends, as a fraction of the capture radius.")]
        public float rippleEnd = 0.3f;
        [Range(0.002f, 0.1f), Tooltip("Ripple thickness as a fraction of the capture radius.")]
        public float rippleThickness = 0.008f;
        [Range(0f, 1f)] public float rippleAlpha = 0.2f;

        [Header("Flag away (the team can't score until its flag is home)")]
        [Range(0f, 1f), Tooltip("Brightness of the whole pad while the team's flag is away, relative to home.")]
        public float awayDim = 0.3f;
        [Tooltip("Ring spin while the flag is away, in turns per second. 0 stops it.")]
        public float awaySpin = 0f;
        [Tooltip("Seconds to fade between home and away.")]
        public float awayFadeTime = 0.3f;

        [Header("Spawn countdown (before the first flag and after a capture)")]
        [Tooltip("Radius of the countdown ring in the middle of the base, in metres (matches the flag's stand).")]
        public float countdownRadius = 1.6f;
        public float countdownThickness = 0.16f;
        [Tooltip("Countdown ring brightness (HDR multiplier).")]
        public float countdownGlow = 1.4f;
        [Range(0f, 1f), Tooltip("How visible the unfilled part of the countdown ring is.")]
        public float countdownTrackAlpha = 0.2f;
        [Range(0f, 1f), Tooltip("When this much of the time has gone, the countdown starts flashing.")]
        public float countdownWarnFrom = 0.75f;
        [Tooltip("Flashes per second at the very end of the countdown.")]
        public float countdownWarnFlashRate = 5f;

        [Header("Shockwaves (the flag spawning, or a capture scored here)")]
        public float shockDuration = 0.6f;
        [Tooltip("Seconds between the two shockwaves of a capture.")]
        public float shockGap = 0.12f;
        [Tooltip("Shockwave start radius as a fraction of the capture radius.")]
        public float shockStartRadius = 0.15f;
        [Tooltip("Shockwave end radius as a fraction of the capture radius.")]
        public float shockEndRadius = 1.35f;
        [Range(0.005f, 0.3f), Tooltip("Shockwave thickness as a fraction of the capture radius.")]
        public float shockThickness = 0.05f;
        public float shockGlow = 1.2f;

        [Header("Scored (a capture lands here)")]
        [Tooltip("How much brighter the rings flash (added to their glow, fading out).")]
        public float scoredFlash = 0.8f;
        [Range(0f, 1f), Tooltip("Additive scorer-colour wash over the floor at the peak of the flash.")]
        public float scoredWashAlpha = 0.25f;
        [Tooltip("Seconds the scored flash takes to fade.")]
        public float scoredFlashTime = 0.8f;
    }
}
