using CQC.Game.UI.Palette;
using UnityEngine;

namespace CQC.Game.Props.Hill.Presentation
{
    /// <summary>Every tunable of the hill's in-world look (<see cref="HillZoneView"/>). Shared by all hills; edit the asset in Assets/Data/Hill.</summary>
    [CreateAssetMenu(fileName = "HillZoneJuice", menuName = "CQC/Hill/Hill Zone Juice")]
    public sealed class HillZoneJuice : ScriptableObject
    {
        [Header("Rim (dark frame round the zone, like the flag bases)")]
        [Range(0f, 0.2f), Tooltip("Rim thickness as a fraction of the radius.")]
        public float rimThickness = 0.035f;
        [Range(0f, 1f)] public float rimAlpha = 0.9f;
        [Tooltip("Rim colour (a dark swatch).")]
        public Superficial35Swatch rimColour = Superficial35Swatch.Ink;

        [Header("Zone ring (dashes at the scoring radius)")]
        [Range(0.005f, 0.2f), Tooltip("Ring thickness as a fraction of the radius (style guide: ~7% for markers, thinner reads better at this size).")]
        public float ringThickness = 0.025f;
        [Min(4), Tooltip("How many dashes make up the ring.")]
        public int ringDashes = 16;
        [Range(0.05f, 0.95f), Tooltip("How much of each dash step is gap.")]
        public float ringDashGap = 0.45f;
        [Tooltip("Ring brightness (HDR multiplier; above 1 blooms).")]
        public float ringGlow = 1.3f;
        [Tooltip("Ring spin while neutral, in turns per second.")]
        public float neutralSpin = 0.015f;
        [Tooltip("Ring spin while held, in turns per second (it 'works' while scoring).")]
        public float heldSpin = 0.06f;
        [Range(0f, 1f), Tooltip("How much the ring breathes. 0 = steady.")]
        public float ringBreath = 0.2f;
        [Tooltip("Seconds per breath.")]
        public float ringBreathTime = 2.4f;

        [Header("Inner ring (faint, just inside the zone ring)")]
        [Range(0.5f, 1f)] public float innerRadius = 0.9f;
        [Range(0.002f, 0.1f)] public float innerThickness = 0.006f;
        [Range(0f, 1f)] public float innerAlpha = 0.35f;

        [Header("Floor (darkest shade of the current colour so the zone reads on the nebula)")]
        [Range(0f, 1f)] public float fillEdgeAlpha = 0.5f;
        [Range(0f, 1f)] public float fillCentreAlpha = 0.25f;
        [Range(0f, 1f), Tooltip("Floor shade: the current colour times this, snapped to the nearest swatch.")]
        public float fillShade = 0.25f;
        [Range(0f, 1f), Tooltip("Additive holder-colour wash over the floor while held.")]
        public float heldWashAlpha = 0.08f;

        [Header("Held pulses (rings flowing outward from the centre while someone scores)")]
        [Tooltip("Seconds between pulses. 0 turns them off.")]
        public float pulseInterval = 1f;
        [Tooltip("Seconds one pulse takes to reach the edge (one per point scored at 1 pt/s).")]
        public float pulseDuration = 1f;
        [Range(0f, 1f), Tooltip("Where pulses start, as a fraction of the radius.")]
        public float pulseStart = 0.15f;
        [Range(0.002f, 0.1f)] public float pulseThickness = 0.01f;
        [Range(0f, 1f)] public float pulseAlpha = 0.3f;

        [Header("Contested (rivals inside: nobody scores)")]
        [Tooltip("Warning colour the ring blinks to.")]
        public Superficial35Swatch contestedColour = Superficial35Swatch.Gold;
        [Tooltip("Blinks per second between the holder/mode colour and the warning colour.")]
        public float contestedBlinkRate = 3f;
        [Range(0f, 1f), Tooltip("Share of each blink spent in the warning colour.")]
        public float contestedDuty = 0.6f;
        [Range(0.002f, 0.1f), Tooltip("Inner ring thickness while contested, as a fraction of the radius (it turns the warning colour).")]
        public float contestedInnerThickness = 0.015f;
        [Range(0f, 1f)] public float contestedInnerAlpha = 0.8f;
        [Tooltip("Ring spin while contested, in turns per second (negative = backwards: 'stalled').")]
        public float contestedSpin = -0.03f;

        [Header("Neutral (live, nobody holding it)")]
        [Tooltip("Colour of a live hill nobody holds: neutral, so any pilot or team colour reads as a change when it's taken.")]
        public Superficial35Swatch neutralColour = Superficial35Swatch.White;
        [Range(0f, 1f), Tooltip("Brightness of a neutral hill relative to a held one (white blooms hard, so it's toned down).")]
        public float neutralGlow = 0.5f;

        [Header("Pending (next hill, locked until its activation delay ends)")]
        [Tooltip("Colour of a pending hill: greyed out until it goes live.")]
        public Superficial35Swatch pendingColour = Superficial35Swatch.Gray;
        [Range(0f, 1f), Tooltip("Brightness of the whole zone while pending, relative to live.")]
        public float pendingDim = 0.55f;
        [Tooltip("Radius of the activation ring in the centre, in metres.")]
        public float activationRadius = 3f;
        public float activationThickness = 0.18f;
        public float activationGlow = 1.4f;
        [Range(0f, 1f)] public float activationTrackAlpha = 0.2f;
        [Range(0f, 1f), Tooltip("When this much of the delay has gone, the activation ring starts flashing.")]
        public float activationWarnFrom = 0.7f;
        [Tooltip("Flashes per second at the very end of the delay.")]
        public float activationWarnFlashRate = 5f;

        [Header("Life arc (Random hills: how much hold time is left before the hill moves)")]
        [Tooltip("Life arc radius as a fraction of the zone radius (sits just outside the rim).")]
        public float lifeRadius = 1.08f;
        [Range(0.002f, 0.1f)] public float lifeThickness = 0.02f;
        public float lifeGlow = 1.2f;
        [Range(0f, 1f)] public float lifeTrackAlpha = 0.1f;
        [Range(0f, 1f), Tooltip("Below this much life left, the arc flashes (the hill is about to move).")]
        public float lifeWarnBelow = 0.2f;
        public float lifeWarnFlashRate = 4f;

        [Header("Icon (the power-up hologram in the centre, like the flag)")]
        [Tooltip("The hill symbol shown in the hologram (white on transparent; tinted by the hill colour).")]
        public Sprite icon;
        [Tooltip("Material with the CQC/PowerUp/Hologram shader (the same one the flag and power-ups use).")]
        public Material iconMaterial;
        [Tooltip("Width and height of the hologram, in metres.")]
        public float iconSize = 4.5f;
        [Tooltip("Hologram brightness while live (HDR; above 1 blooms).")]
        public float iconGlow = 2.2f;
        [Tooltip("Hologram brightness while pending, relative to live.")]
        [Range(0f, 1f)] public float iconPendingGlow = 0.6f;
        [Range(0f, 1f), Tooltip("Alpha of the hologram's dashed frame and panel. 0 = icon only.")]
        public float iconFrameAlpha = 1f;
        [Tooltip("Frame dash crawl speed.")]
        public float iconFrameSpin = 0.04f;
        [Range(0f, 1f), Tooltip("Glitch on capture, fading out with the flash.")]
        public float iconCaptureGlitch = 0.4f;

        [Header("Appear / disappear")]
        [Tooltip("Seconds the zone takes to fade and scale in when it becomes the next hill.")]
        public float appearTime = 0.35f;
        [Range(0.5f, 1.5f), Tooltip("Scale the zone appears from (settles to 1).")]
        public float appearScale = 1.15f;
        [Tooltip("Seconds the zone takes to collapse when it moves.")]
        public float movedTime = 0.4f;

        [Header("Shockwaves (captured, went live, moved)")]
        public float shockDuration = 0.6f;
        [Tooltip("Seconds between the two shockwaves of a capture.")]
        public float shockGap = 0.12f;
        public float shockStartRadius = 0.15f;
        public float shockEndRadius = 1.35f;
        [Range(0.005f, 0.3f)] public float shockThickness = 0.05f;
        public float shockGlow = 1.2f;

        [Header("Captured flash")]
        [Tooltip("How much brighter the rings flash on a capture (added to their glow, fading out).")]
        public float capturedFlash = 0.8f;
        [Range(0f, 1f)] public float capturedWashAlpha = 0.25f;
        public float capturedFlashTime = 0.8f;
        [Tooltip("Seconds the ring takes to change colour on a capture or loss.")]
        public float colourBlendTime = 0.25f;
    }
}
