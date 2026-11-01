using UnityEngine;

namespace CQC.Game.Props.CTF.Presentation
{
    /// <summary>Every tunable of the flag's look. Shared by all flags; edit the asset in Assets/Data/CTF.</summary>
    [CreateAssetMenu(menuName = "CQC/CTF/Flag Juice", fileName = "FlagJuice")]
    public sealed class FlagJuice : ScriptableObject
    {
        [Header("Docked (at the team base)")]
        [Tooltip("Hologram size while on its stand (1 = the prefab's size).")]
        public float dockedSize = 1f;
        [Tooltip("Hologram brightness while on its stand (HDR multiplier; above 1 blooms).")]
        public float dockedGlow = 1.6f;
        [Tooltip("Seconds between the small glitch blips while on its stand. 0 turns them off.")]
        public float dockedBlipInterval = 3f;
        [Tooltip("How fast the hologram's dashed frame crawls round while on its stand.")]
        public float dockedFrameSpin = 0.04f;
        [Tooltip("Radius of the stand ring drawn under the flag, in metres.")]
        public float standRadius = 1.45f;
        [Tooltip("Thickness of the stand ring, in metres.")]
        public float standThickness = 0.08f;
        [Tooltip("Radius of the dashed outer stand ring, in metres.")]
        public float standOuterRadius = 1.75f;
        [Tooltip("Thickness of the dashed outer stand ring, in metres.")]
        public float standOuterThickness = 0.05f;
        [Tooltip("How fast the dashed outer ring turns, in turns per second.")]
        public float standSpin = 0.05f;
        [Tooltip("Stand ring brightness (HDR multiplier).")]
        public float standGlow = 0.55f;
        [Range(0f, 1f), Tooltip("How much the stand ring breathes in and out. 0 = steady.")]
        public float standBreath = 0.25f;
        [Tooltip("Seconds per stand ring breath.")]
        public float standBreathTime = 2.4f;

        [Header("Dropped (loose in the arena)")]
        public float droppedSize = 1f;
        public float droppedGlow = 1.8f;
        [Range(0f, 1f), Tooltip("How much the hologram blinks brighter and dimmer while loose, to draw the eye. 0 = steady.")]
        public float droppedBlink = 0.45f;
        [Tooltip("Seconds per blink while loose.")]
        public float droppedBlinkTime = 0.8f;
        [Tooltip("Seconds between glitch blips while loose. Shorter than docked so a loose flag looks unsettled.")]
        public float droppedBlipInterval = 1.1f;
        public float droppedFrameSpin = 0.12f;
        [Tooltip("Seconds between the rings that ping outward from a loose flag. 0 turns them off.")]
        public float pingInterval = 1.2f;
        [Tooltip("How long one ping ring takes to fade out, in seconds.")]
        public float pingDuration = 0.9f;
        public float pingStartRadius = 0.9f;
        public float pingEndRadius = 3f;
        public float pingThickness = 0.08f;
        [Tooltip("Ping ring brightness (HDR multiplier).")]
        public float pingGlow = 0.9f;

        [Header("Reset timer (dropped, counting down to going back to base)")]
        [Tooltip("Radius of the countdown ring round a loose flag, in metres.")]
        public float timerRadius = 1.3f;
        public float timerThickness = 0.1f;
        [Tooltip("Countdown ring brightness (HDR multiplier).")]
        public float timerGlow = 0.9f;
        [Range(0f, 1f), Tooltip("How visible the empty part of the countdown ring is.")]
        public float timerTrackAlpha = 0.15f;
        [Range(0f, 1f), Tooltip("When this much of the time has gone, the ring starts flashing as a warning.")]
        public float timerWarnFrom = 0.75f;
        [Tooltip("Flashes per second at the very end of the countdown.")]
        public float timerWarnFlashRate = 6f;

        [Header("Carried (following a ship)")]
        [Tooltip("Smaller than docked so it reads as cargo and doesn't hide the ship.")]
        public float carriedSize = 0.7f;
        public float carriedGlow = 2.4f;
        [Range(0f, 1f), Tooltip("Frame alpha while carried. Lower lets the icon do the talking.")]
        public float carriedFrameAlpha = 0.7f;
        [Tooltip("Seconds between glitch blips while carried. 0 turns them off.")]
        public float carriedBlipInterval = 0f;
        [Tooltip("Fast frame crawl so a carried flag looks on the move.")]
        public float carriedFrameSpin = 0.35f;

        [Header("Glitch blips")]
        public float blipDuration = 0.12f;
        [Range(0f, 1f)] public float blipStrength = 0.5f;

        [Header("Changing state: each change has its own juice")]
        [Tooltip("Docked -> Carried: an enemy grabs the flag off its stand. The biggest moment.")]
        public FlagChangeJuice takenFromBase = new() {
            duration = 0.35f, glitch = 1f, glitchTime = 0.25f, flash = 1f, sizeBounce = 2.5f, burstRing = true,
            stand = FlagChangeJuice.StandMotion.BlowOut,
        };
        [Tooltip("Dropped -> Carried: a ship picks up a loose flag.")]
        public FlagChangeJuice pickedUp = new() {
            duration = 0.3f, glitch = 0.7f, glitchTime = 0.15f, flash = 0.8f, sizeBounce = 2f, burstRing = true,
        };
        [Tooltip("Carried -> Dropped: the carrier loses the flag. Stutters like a bad signal.")]
        public FlagChangeJuice dropped = new() {
            duration = 0.35f, glitch = 1f, glitchTime = 0.5f, flash = 0.3f, sizeBounce = 1.2f,
        };
        [Tooltip("Carried -> Docked: the flag is brought back onto a stand.")]
        public FlagChangeJuice broughtToBase = new() {
            duration = 0.45f, glitch = 0.3f, glitchTime = 0.15f, flash = 1f, sizeBounce = 1.7f, burstRing = true,
            switchOn = true, stand = FlagChangeJuice.StandMotion.SlamIn,
        };
        [Tooltip("Dropped -> Docked: a loose flag is reset to its stand.")]
        public FlagChangeJuice returnedToBase = new() {
            duration = 0.45f, glitch = 0.3f, glitchTime = 0.15f, flash = 1f, sizeBounce = 1.7f, burstRing = true,
            switchOn = true, stand = FlagChangeJuice.StandMotion.SlamIn,
        };
        [Tooltip("Docked -> Dropped: the flag is knocked off its stand without anyone holding it.")]
        public FlagChangeJuice knockedOff = new() {
            duration = 0.35f, glitch = 0.8f, glitchTime = 0.3f, flash = 0.5f, sizeBounce = 1.5f,
            stand = FlagChangeJuice.StandMotion.BlowOut,
        };

        [Tooltip("Respawning -> Docked: the flag spawns back on its stand after the countdown (match start or after a capture).")]
        public FlagChangeJuice respawned = new() {
            duration = 0.5f, glitch = 0.6f, glitchTime = 0.3f, flash = 1f, sizeBounce = 2f, burstRing = true,
            switchOn = true, stand = FlagChangeJuice.StandMotion.SlamIn,
        };

        [Header("Captured (brought into the scoring base)")]
        [Range(0f, 1f), Tooltip("How far the flag is pulled towards the middle of the scoring base as it locks (0 = stays where it is).")]
        public float captureZipToCentre = 0.3f;
        [Tooltip("The flag never lands closer than this to the middle of the scoring base, in metres, so it doesn't sit on top of that team's own flag.")]
        public float captureKeepClear = 3.4f;
        [Tooltip("Seconds the flag takes to lock into place.")]
        [Min(0.01f)] public float captureZipTime = 0.22f;
        [Tooltip("Hologram size when it locks in (1 = the prefab's size).")]
        public float captureSize = 1.4f;
        [Range(0f, 4f), Tooltip("How much it overshoots that size when it lands.")]
        public float captureSizeBounce = 2.5f;
        [Tooltip("Hologram brightness when it lands (HDR multiplier).")]
        public float captureGlow = 4f;
        [Tooltip("The flag turns the scoring team's colour as it lands. Off keeps it in its own colour so it reads as the enemy flag being taken in.")]
        public bool captureTakesScorerColour = false;
        [Tooltip("Seconds it sits on the scoring base, glowing, before it beams out.")]
        [Min(0f)] public float captureHoldTime = 0.3f;
        [Tooltip("Seconds the beam-out takes (the hologram collapses to a line and a dot, like an old TV switching off).")]
        [Min(0.01f)] public float captureBeamOutTime = 0.3f;
        [Range(0f, 1f), Tooltip("How hard it glitches as it beams out.")]
        public float captureBeamOutGlitch = 0.8f;
        [Tooltip("Size of the burst ring fired from the flag as it locks in, relative to the normal burst ring. 0 = none (the base fires its own shockwaves).")]
        public float captureBurstScale = 0f;

        [Header("Burst ring and stand rings")]
        [Tooltip("How long the burst ring takes to fade out, in seconds.")]
        public float burstDuration = 0.45f;
        public float burstStartRadius = 0.6f;
        public float burstEndRadius = 2.8f;
        public float burstThickness = 0.14f;
        public float burstGlow = 1.2f;
        [Tooltip("How far out the stand rings start when they slam in, or end when they blow out (1 = resting size).")]
        public float standMotionReach = 2.2f;

        /// <summary>The juice for one change, picked by the old and new state.</summary>
        public FlagChangeJuice For(FlagVisualState from, FlagVisualState to) => (from, to) switch {
            (FlagVisualState.Docked, FlagVisualState.Carried) => takenFromBase,
            (FlagVisualState.Dropped, FlagVisualState.Carried) => pickedUp,
            (FlagVisualState.Carried, FlagVisualState.Dropped) => dropped,
            (FlagVisualState.Carried, FlagVisualState.Docked) => broughtToBase,
            (FlagVisualState.Dropped, FlagVisualState.Docked) => returnedToBase,
            (FlagVisualState.Respawning, FlagVisualState.Docked) => respawned,
            (FlagVisualState.Captured, FlagVisualState.Docked) => respawned,
            _ => knockedOff,
        };

        [Header("Facing")]
        [Tooltip("Keep the icon upright on screen while the flag spins or turns with its carrier.")]
        public bool keepUpright = true;
    }
}
