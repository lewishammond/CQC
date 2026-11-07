using TMPro;
using UnityEngine;

namespace CQC.Game.UI.MatchIntro
{
    /// <summary>
    /// Every timing, size and strength the match intro uses. The intro speaks the menus' language: smooth OutCubic
    /// motion, parts that fade and slide in with a small stagger, pixel-rounded plates and frames, Cyan focus accents,
    /// and one motif (lock-on brackets) shared by the ships, the mode card and the countdown.
    /// </summary>
    [CreateAssetMenu(fileName = "MatchIntroJuice", menuName = "CQC/UI/Juice/Match Intro", order = -898)]
    public sealed class MatchIntroJuice : ScriptableObject
    {
        [Header("Look")]
        [Tooltip("Headings: mode title, countdown, ship callsigns.")]
        public TMP_FontAsset headingFont;
        [Tooltip("Labels and body text.")]
        public TMP_FontAsset bodyFont;
        [Tooltip("Pixel-rounded plate the menus use for panels (9-sliced).")]
        public Sprite plateSprite;
        [Tooltip("Pixel-rounded outline the menus use for focus frames (9-sliced).")]
        public Sprite frameSprite;
        [Tooltip("Menu background material, so the reveal wipe's curtain matches the menu transitions.")]
        public Material revealCurtainMaterial;
        [Tooltip("Stroke weight for brackets and frames, in reference pixels (1080p).")]
        [Min(1f)] public float strokeWeight = 8f;

        [Header("Rhythm")]
        [Tooltip("Seconds per beat. Every part of the intro starts on a quarter of this.")]
        [Min(0.1f)] public float beat = 0.5f;
        [Tooltip("Menu-style entrance: duration of a part's fade and slide in.")]
        [Min(0.01f)] public float partIn = 0.28f;
        [Tooltip("Menu-style exit duration.")]
        [Min(0.01f)] public float partOut = 0.16f;
        [Tooltip("Delay between successive parts of one element, as the menus stagger theirs.")]
        [Min(0f)] public float partStagger = 0.04f;
        [Tooltip("How far parts slide as they fade in, in reference pixels.")]
        public float partSlide = 18f;

        [Header("Reveal")]
        [Tooltip("Seconds for the menu-style wipe to sweep off the arena.")]
        [Min(0.01f)] public float revealWipe = 0.3f;
        [Tooltip("Every camera starts this far out and settles in, in sync.")]
        [Min(1f)] public float revealZoom = 1.15f;
        [Min(0f)] public float revealSettle = 1f;

        [Header("Ship Rings")]
        [Tooltip("Quarter-beats between each ship's ring landing.")]
        [Min(0)] public int reticleStaggerQuarters = 1;
        [Tooltip("Ring radius as a multiple of the ship's visual radius.")]
        [Min(0.5f)] public float reticleRadius = 1.6f;
        [Tooltip("Ring stroke as a fraction of the ring radius.")]
        [Range(0.01f, 0.3f)] public float reticleStroke = 0.07f;
        [Min(1)] public int reticleDashes = 16;
        [Tooltip("Ring starts at this multiple of its size and spins down onto the ship.")]
        [Min(1f)] public float reticleRingFrom = 2.2f;
        [Tooltip("Seconds for the shockwave to roll out as a ring lands.")]
        [Min(0.01f)] public float reticleShockwave = 0.45f;
        [Tooltip("How far the shockwave reaches, as a multiple of the ring radius.")]
        [Min(1f)] public float reticleShockwaveScale = 2f;
        [Tooltip("Degrees per second the ring idles at once locked.")]
        public float reticleIdleSpin = 30f;
        [Tooltip("Slot label (P1) height as a multiple of the ring radius.")]
        [Min(0f)] public float reticleLabelSize = 0.4f;
        [Tooltip("Callsign height as a multiple of the ring radius.")]
        [Min(0f)] public float reticleCallsignSize = 0.5f;
        [Tooltip("Seconds for the callsign letters to roll into place.")]
        [Min(0f)] public float callsignRoll = 0.35f;
        [Tooltip("Seconds the P1 label and callsign stay with each ship after GO, before fading.")]
        [Min(0f)] public float nameLinger = 3f;

        [Header("Arena")]
        [Tooltip("EXPERIMENT: a light in the pilot's colour pulses as each ring lands (lit sprites only). Untick to revert.")]
        public bool landingLight = true;
        [Min(0f)] public float landingLightIntensity = 2.5f;
        [Tooltip("Light radius as a multiple of the ring radius.")]
        [Min(0f)] public float landingLightRadius = 4f;
        [Min(0.01f)] public float landingLightDuration = 0.8f;
        [Tooltip("EXPERIMENT: the space background sits darker through the intro and powers on at GO. Untick to revert.")]
        public bool arenaWakeUp = true;
        [Tooltip("Extra background darkness during the intro (0 to 1).")]
        [Range(0f, 1f)] public float arenaIntroDim = 0.35f;
        [Tooltip("The background flickers like lights coming on before it settles.")]
        public bool arenaWakeFlicker = true;
        [Min(0.01f)] public float arenaWakeSettle = 0.6f;

        [Tooltip("EXPERIMENT: unseen lights in the pilot's colour orbit each ship, sweeping it with colour. Untick to revert.")]
        public bool orbitLights = true;
        [Min(1)] public int orbitCount = 3;
        [Tooltip("Degrees per second the orbiting lights travel.")]
        public float orbitSpeed = 150f;
        [Tooltip("Orbit radius as a multiple of the ring radius.")]
        [Min(0f)] public float orbitRadius = 1f;
        [Tooltip("Brightness of the ship ring and its P1/P2 label in stops above 1. Above 0 they bloom slightly.")]
        [Range(0f, 2f)] public float reticleGlowStops = 0.3f;
        [Tooltip("Strength of the 2D light each orbiter casts on the ship as it passes.")]
        [Min(0f)] public float orbitLightIntensity = 2.5f;
        [Tooltip("Reach of each orbiter's light, as a multiple of the ring radius.")]
        [Min(0f)] public float orbitLightRadius = 1.4f;

        [Header("Lock-on Brackets")]
        [Tooltip("UI brackets start this far out before locking, in reference pixels.")]
        public float bracketLockFrom = 40f;
        [Tooltip("Bracket arm length in reference pixels.")]
        [Min(4f)] public float bracketArm = 44f;
        [Tooltip("Gap between a bracket and the thing it frames, in reference pixels.")]
        public float bracketGap = 16f;
        [Tooltip("How far brackets kick out on a beat pulse, in reference pixels (world brackets scale the same).")]
        public float bracketPulse = 20f;
        [Min(0.01f)] public float bracketPulseDuration = 0.22f;

        [Header("Mode Card")]
        [Tooltip("Beats between the last ship name landing and the mode bar fading in.")]
        [Min(0f)] public float cardDelayBeats = 3f;
        [Range(0f, 1f)] public float dimAlpha = 0.55f;
        [Tooltip("Darken the arena towards a deep shade of the mode's colour, as the menus tint their background.")]
        public bool tintDim = true;
        [Tooltip("How deep the dim's tint is: higher picks a darker swatch of the mode's hue.")]
        [Range(0f, 1f)] public float dimTintDepth = 0.6f;
        [Tooltip("Ship rings and names fade to this while the mode card is up, so they don't show through it.")]
        [Range(0f, 1f)] public float ringsBehindCard = 0.12f;
        [Tooltip("EXPERIMENT: the mode icon spins down and locks as the card appears, like the ship rings. Untick to revert.")]
        public bool spinModeIcon = true;
        [Tooltip("Letterbox bar height as a fraction of the screen.")]
        [Range(0f, 0.3f)] public float letterboxHeight = 0.1f;
        [Tooltip("Card bar width as a fraction of the screen width.")]
        [Range(0.2f, 1f)] public float cardWidth = 0.9f;
        [Tooltip("Card bar height in reference pixels.")]
        [Min(40f)] public float cardHeight = 200f;
        [Tooltip("Beats the card holds once fully in.")]
        [Min(0f)] public float cardHoldBeats = 4f;
        [Min(0f)] public float titleSize = 104f;
        [Min(0f)] public float objectiveSize = 46f;
        [Tooltip("Gap between the card bar and the objective line, in reference pixels.")]
        [Min(0f)] public float objectiveGap = 36f;
        [Tooltip("Beats after the title lands before the objective fades in on its own.")]
        [Min(0f)] public float objectiveDelayBeats = 1f;
        [Tooltip("Seconds for the title letters to roll into place.")]
        [Min(0f)] public float titleRoll = 0.4f;

        [Header("Countdown")]
        [Tooltip("Beats per countdown number.")]
        [Min(1)] public int beatsPerCount = 2;
        [Tooltip("Plate behind the digit, so it reads cleanly over split-screen seams.")]
        public Vector2 countdownPlateSize = new(300f, 300f);
        [Min(0f)] public float countdownSize = 200f;
        [Tooltip("Seconds for a digit to roll through its slot.")]
        [Min(0.01f)] public float digitRoll = 0.18f;
        [Tooltip("Each number lands slightly large and settles to size. 1 for no settle.")]
        [Min(1f)] public float digitSettleScale = 1.15f;
        [Tooltip("The last count's bracket kick, as a multiple of a normal beat's.")]
        [Min(1f)] public float finalCountKick = 2.2f;
        [Tooltip("The last count lands this large and settles, instead of the normal settle scale.")]
        [Min(1f)] public float finalCountSettleScale = 1.35f;

        [Header("Panels")]
        [Tooltip("Opacity of the dark card and countdown fill; the arena shows through a little.")]
        [Range(0f, 1f)] public float panelFillAlpha = 0.6f;

        [Header("GO")]
        [Tooltip("Beats GO holds before clearing away.")]
        [Min(0f)] public float goHoldBeats = 1f;
        [Tooltip("Flash in the mode's colour as GO lands.")]
        [Range(0f, 1f)] public float goFlash = 0.22f;
        [Tooltip("GO bar width as a fraction of the screen width; the countdown box bursts open to this.")]
        [Range(0.2f, 1f)] public float goBarWidth = 0.9f;
        [Min(40f)] public float goBarHeight = 230f;
        [Min(0f)] public float goTextSize = 190f;
        [Tooltip("GO slams in from this scale.")]
        [Min(1f)] public float goSlamScale = 1.6f;
        [Tooltip("Seconds for the box to burst open into the bar.")]
        [Min(0.01f)] public float goBurst = 0.2f;
        [Tooltip("Rectangular shockwaves rippling out from the bar.")]
        [Min(0)] public int goShockwaves = 2;
        [Tooltip("How far each shockwave grows, in reference pixels.")]
        [Min(0f)] public float goShockwaveGrow = 420f;
        [Min(0.01f)] public float goShockwaveDuration = 0.5f;
        [Tooltip("How far the countdown brackets fly apart on GO, in reference pixels.")]
        [Min(0f)] public float goBracketFling = 900f;
        [Min(0f)] public float hudFade = 0.3f;

        /// <summary>The bracket fields above, packed for <see cref="BracketFrame"/>.</summary>
        public BracketStyle BracketStyle => new() {
            strokeWeight = strokeWeight,
            bracketArm = bracketArm,
            bracketGap = bracketGap,
            bracketLockFrom = bracketLockFrom,
            bracketPulse = bracketPulse,
            bracketPulseDuration = bracketPulseDuration,
            partIn = partIn,
        };
    }
}
