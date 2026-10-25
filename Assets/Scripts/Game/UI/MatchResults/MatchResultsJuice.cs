using CQC.Game.UI.Palette;
using TMPro;
using UnityEngine;

namespace CQC.Game.UI.MatchResults
{
    /// <summary>
    /// Every timing, size and strength the match results screen uses. It speaks the intro's language: a beat grid,
    /// menu-style entrances, pixel plates and frames, and one climax per screen (the match winner, or the playlist
    /// champion after a playlist's last match).
    /// </summary>
    [CreateAssetMenu(fileName = "MatchResultsJuice", menuName = "CQC/UI/Juice/Match Results", order = -897)]
    public sealed class MatchResultsJuice : ScriptableObject
    {
        [Header("Look")]
        [Tooltip("Headings: title, banner, callsigns, scores.")]
        public TMP_FontAsset headingFont;
        [Tooltip("Labels and body text.")]
        public TMP_FontAsset bodyFont;
        [Tooltip("Pixel-rounded plate the menus use for panels (9-sliced).")]
        public Sprite plateSprite;
        [Tooltip("Pixel-rounded outline the menus use for focus frames (9-sliced).")]
        public Sprite frameSprite;
        [Tooltip("Width of each row's colour edge strip, in reference pixels (1080p).")]
        [Min(1f)] public float strokeWeight = 8f;

        [Header("Rhythm")]
        [Tooltip("Seconds per beat. Every part of the screen starts on a quarter of this.")]
        [Min(0.1f)] public float beat = 0.5f;
        [Tooltip("Menu-style entrance: duration of a part's fade and slide in.")]
        [Min(0.01f)] public float partIn = 0.28f;
        [Tooltip("Menu-style exit duration.")]
        [Min(0.01f)] public float partOut = 0.16f;
        [Tooltip("Delay between successive parts of one element, as the menus stagger theirs.")]
        [Min(0f)] public float partStagger = 0.04f;
        [Tooltip("How far parts slide as they fade in, in reference pixels.")]
        public float partSlide = 18f;

        [Header("Skip")]
        [Tooltip("Seconds after the screen opens, or after a skip, before another press skips. Stops a held fire button or a double press from skipping twice.")]
        [Min(0f)] public float skipGrace = 0.6f;
        [Tooltip("Seconds after the screen opens before the skip prompt fades in.")]
        [Min(0f)] public float skipPromptDelay = 1f;
        [Min(0f)] public float skipPromptSize = 26f;
        [Tooltip("Distance of the skip prompt from the screen's right edge, in reference pixels.")]
        [Min(0f)] public float skipPromptMargin = 48f;

        [Header("Screen")]
        [Range(0f, 1f)] public float dimAlpha = 0.82f;
        [Tooltip("Darken the arena towards a deep shade of the mode's colour.")]
        public bool tintDim = true;
        [Tooltip("How deep the dim's tint is: higher picks a darker swatch of the mode's hue.")]
        [Range(0f, 1f)] public float dimTintDepth = 0.9f;
        [Tooltip("Letterbox bar height as a fraction of the screen.")]
        [Range(0f, 0.2f)] public float letterboxHeight = 0.07f;
        [Tooltip("Opacity of the dark row plates; the arena shows through a little.")]
        [Range(0f, 1f)] public float panelFillAlpha = 0.6f;
        [Tooltip("EXPERIMENT: the space background dims under the results and powers back up at each climax. Untick to revert.")]
        public bool arenaReacts = true;
        [Range(0f, 1f)] public float arenaDim = 0.4f;
        [Tooltip("Seconds for the HUD to fade out as the screen opens, and back in as it closes.")]
        [Min(0f)] public float hudFade = 0.3f;

        [Header("Title")]
        [Min(0f)] public float titleSize = 64f;
        [Tooltip("Space between the title text and the edge of its plate, in reference pixels.")]
        public Vector2 titlePadding = new(36f, 8f);
        [Min(0f)] public float subtitleSize = 32f;
        [Tooltip("Seconds for title letters to roll into place.")]
        [Min(0f)] public float titleRoll = 0.4f;
        [Min(0f)] public float iconSize = 80f;
        [Tooltip("EXPERIMENT: the mode icon spins down and locks as the title lands, like the intro's. Untick to revert.")]
        public bool spinModeIcon = true;

        [Header("Rows")]
        [Tooltip("Row width as a fraction of the screen width.")]
        [Range(0.3f, 0.9f)] public float rowWidth = 0.6f;
        [Min(40f)] public float maxRowHeight = 100f;
        [Min(40f)] public float minRowHeight = 60f;
        [Tooltip("Gap between rows, in reference pixels.")]
        [Min(0f)] public float rowGap = 16f;
        [Min(0f)] public float nameSize = 44f;
        [Tooltip("Team member callsigns under a team's name.")]
        [Min(0f)] public float memberSize = 24f;
        [Min(0f)] public float placeSize = 32f;
        [Min(0f)] public float valueSize = 48f;
        [Min(0f)] public float unitSize = 22f;
        [Tooltip("Quarter-beats between each row arriving, last place first.")]
        [Min(1)] public int rowRevealQuarters = 2;
        [Tooltip("Seconds for a score to count up.")]
        [Min(0.01f)] public float countUp = 0.6f;
        [Tooltip("Steps a counting score shows; more is smoother.")]
        [Range(2, 60)] public int countUpFrames = 24;
        [Tooltip("Seconds for callsigns to roll into place.")]
        [Min(0f)] public float nameRoll = 0.3f;
        [Tooltip("A row's place badge lands slightly large and settles. 1 for no settle.")]
        [Min(1f)] public float rowSettleScale = 1.15f;
        [Tooltip("Show each pilot's ship beside their callsign.")]
        public bool showShips = true;
        [Tooltip("Ship size as a fraction of the row height.")]
        [Range(0.3f, 0.9f)] public float shipSize = 0.62f;
        [Tooltip("Height of the slim score bar along the bottom of each row, in reference pixels.")]
        [Min(1f)] public float barHeight = 6f;
        [Tooltip("Opacity of the empty track behind the score bar.")]
        [Range(0f, 1f)] public float barTrackAlpha = 0.35f;

        [Header("Winner")]
        [Tooltip("EXPERIMENT: before the winner, the contenders' callsigns cycle through the banner in their colours and slow to a stop on the winner. Untick for a plain pause.")]
        public bool drumroll = true;
        [Tooltip("Callsigns the drumroll shows, one per quarter-beat until it slows.")]
        [Min(1)] public int drumrollTicks = 9;
        [Tooltip("How many of the last callsigns are slowed down.")]
        [Min(0)] public int drumrollSlowTicks = 3;
        [Tooltip("Quarter-beats each slowed callsign holds.")]
        [Min(1)] public int drumrollSlowQuarters = 2;
        [Tooltip("Opacity of a cycling callsign; the one it lands on is full.")]
        [Range(0f, 1f)] public float drumrollTextAlpha = 0.55f;
        [Tooltip("Extra beats after the drumroll lands (or after the last row, without one) before the winner is revealed.")]
        [Min(0f)] public float revealPauseBeats = 0.25f;
        [Tooltip("Beats after the winner lands before the rest of the field fills in beneath, second place down.")]
        [Min(0f)] public float fieldDelayBeats = 1f;
        [Tooltip("Winner banner width as a fraction of the screen width.")]
        [Range(0.3f, 1f)] public float bannerWidth = 0.86f;
        [Min(40f)] public float bannerHeight = 120f;
        [Min(0f)] public float bannerTextSize = 72f;
        [Tooltip("Opacity of the banner's dark plate; its frame and edges carry the winner's colour.")]
        [Range(0f, 1f)] public float bannerFillAlpha = 0.85f;
        [Tooltip("Letter spacing of the banner words.")]
        public float bannerLetterSpacing = 14f;
        [Tooltip("Climax: the banner word slams in from this scale.")]
        [Min(1f)] public float slamScale = 1.6f;
        [Tooltip("Accent: the banner word settles from this scale.")]
        [Min(1f)] public float accentScale = 1.35f;
        [Tooltip("Seconds for the banner to burst open to full width.")]
        [Min(0.01f)] public float burst = 0.2f;
        [Tooltip("Flash in the winner's colour at the climax.")]
        [Range(0f, 1f)] public float flash = 0.2f;
        [Min(0)] public int shockwaves = 2;
        [Tooltip("How far each shockwave grows, in reference pixels.")]
        [Min(0f)] public float shockwaveGrow = 420f;
        [Min(0.01f)] public float shockwaveDuration = 0.5f;
        [Tooltip("Beats the match results hold before the playlist standings.")]
        [Min(0f)] public float matchHoldBeats = 6f;

        [Header("Awards")]
        [Tooltip("Size of each award card, in reference pixels.")]
        public Vector2 cardSize = new(400f, 300f);
        [Min(0f)] public float cardGap = 32f;
        [Min(0f)] public float awardTitleSize = 24f;
        [Min(0f)] public float awardNameSize = 52f;
        [Min(0f)] public float awardDetailSize = 30f;
        [Min(0f)] public float awardShipSize = 92f;
        [Tooltip("Quarter-beats between each award card arriving.")]
        [Min(1)] public int awardStaggerQuarters = 2;
        [Tooltip("Beats the awards hold before the playlist standings (or the screen closing).")]
        [Min(0f)] public float awardsHoldBeats = 5f;

        [Header("Next Match")]
        [Tooltip("Size of the next map's preview, in reference pixels.")]
        public Vector2 nextPreviewSize = new(720f, 405f);
        [Min(0f)] public float nextModeNameSize = 76f;
        [Min(0f)] public float nextMapNameSize = 34f;
        [Tooltip("Size of each later match's thumbnail in the strip under the next match, in reference pixels.")]
        public Vector2 laterThumbSize = new(240f, 135f);
        [Min(0f)] public float laterModeNameSize = 26f;
        [Min(0f)] public float laterLabelSize = 20f;
        [Tooltip("Gap between the later thumbnails, and between the next match and the strip, in reference pixels.")]
        [Min(0f)] public float laterGap = 28f;
        [Tooltip("Most later matches the strip shows; the rest are left off.")]
        [Min(0)] public int laterMax = 5;
        [Tooltip("Quarter-beats between each later thumbnail arriving.")]
        [Min(1)] public int laterStaggerQuarters = 1;
        [Tooltip("Beats the next match holds before the screen closes.")]
        [Min(0f)] public float nextHoldBeats = 5f;

        [Header("Champion")]
        [Tooltip("The champion's plate after a playlist's last match, in reference pixels. Shared wins sit side by side, scaled to fit.")]
        public Vector2 championPlateSize = new(980f, 640f);
        [Min(0f)] public float championShipSize = 280f;
        [Min(0f)] public float championNameSize = 150f;
        [Min(0f)] public float championStatSize = 60f;
        [Tooltip("How far below its spot the champion's ship starts, in reference pixels: far enough to fly in from off screen.")]
        [Min(0f)] public float championShipFlyDistance = 1200f;
        [Tooltip("How far to the side it starts, so shared champions swoop in on a curve from the side they sit on. A lone (or centred) champion comes straight up from the bottom.")]
        public float championShipArc = 520f;
        [Tooltip("Seconds the flight takes, from off screen to just past its spot.")]
        [Min(0.01f)] public float championShipFly = 0.55f;
        [Tooltip("Scale the ship starts at (closer to the camera), shrinking to 1 as it arrives.")]
        [Min(0.1f)] public float championShipFlyScale = 1.5f;
        [Tooltip("How far past its spot it flies before settling back, in reference pixels.")]
        [Min(0f)] public float championShipOvershoot = 40f;
        [Min(0.01f)] public float championShipSettle = 0.3f;
        [Tooltip("Afterimages trailing the ship in the champion's colour. 0 for none.")]
        [Min(0)] public int championTrailCount = 3;
        [Tooltip("Seconds each afterimage lags behind the one in front.")]
        [Min(0.001f)] public float championTrailLag = 0.035f;
        [Range(0f, 1f)] public float championTrailAlpha = 0.45f;
        [Tooltip("Chip for the champion's place in each match, under the plate.")]
        public Vector2 championChipSize = new(108f, 54f);
        [Min(0f)] public float championChipGap = 12f;
        [Tooltip("Gap between champions when the win is shared.")]
        [Min(0f)] public float championGap = 40f;
        [Tooltip("The champion's frame breathes on the beat while the screen holds.")]
        public bool championFramePulse = true;
        [Tooltip("Beats the champion holds before the screen closes.")]
        [Min(0f)] public float championHoldBeats = 10f;

        [Header("Confetti")]
        [Tooltip("Confetti for the playlist champion: corner cannons at the climax, then a drizzle while it holds.")]
        public bool confetti = true;
        [Tooltip("Chips each bottom-corner cannon fires.")]
        [Min(0)] public int confettiBurst = 70;
        [Tooltip("Chips per second drifting down from the top while the champion holds.")]
        [Min(0f)] public float confettiDrizzle = 16f;
        [Tooltip("Most chips on screen at once.")]
        [Min(1)] public int confettiMax = 320;
        [Tooltip("Smallest and largest chip, in reference pixels.")]
        public Vector2 confettiSize = new(8f, 16f);
        [Tooltip("Slowest and fastest launch speed, in reference pixels per second.")]
        public Vector2 confettiSpeed = new(2000f, 2700f);
        [Tooltip("How far the cannons lean in from straight up, in degrees.")]
        [Range(0f, 80f)] public float confettiAngle = 25f;
        [Tooltip("Random spread around the cannon's aim, in degrees.")]
        [Range(0f, 45f)] public float confettiSpread = 14f;
        [Min(0f)] public float confettiGravity = 1000f;
        [Tooltip("Air drag; higher slows chips sooner so they float.")]
        [Min(0f)] public float confettiDrag = 0.9f;
        [Tooltip("Side-to-side sway of falling chips, in reference pixels per second.")]
        [Min(0f)] public float confettiFlutter = 70f;
        [Tooltip("Seconds a chip lives before fading.")]
        [Min(0.1f)] public float confettiLife = 5f;

        [Header("Playlist")]
        [Tooltip("Icon beside the title over the playlist standings, in place of the last mode's.")]
        public Sprite playlistIcon;
        [Tooltip("Context colour of the playlist standings (title plate, dim tint), in place of the last mode's.")]
        public Superficial35Swatch playlistColor = Superficial35Swatch.Cyan;

        [Header("Standings")]
        [Tooltip("Quarter-beats between each pilot's points landing.")]
        [Min(1)] public int pointsStaggerQuarters = 2;
        [Tooltip("Size of the +points chip beside each row.")]
        public Vector2 chipSize = new(112f, 52f);
        [Min(0f)] public float chipTextSize = 32f;

        [Header("Place Changes")]
        [Tooltip("Seconds for standings rows to slide to their new places.")]
        [Min(0.01f)] public float reorder = 0.5f;
        [Tooltip("Rows that climb grow to this while they overtake, drawn above the rest. 1 for no lift.")]
        [Min(1f)] public float climbLift = 1.06f;
        [Tooltip("How far climbing rows swing out to the side as they overtake, in reference pixels.")]
        [Min(0f)] public float climbSwing = 56f;
        [Tooltip("Climbing rows' frames flash white and settle back to the pilot's colour.")]
        public bool climbFlash = true;
        [Tooltip("Rows that drop sink to this opacity while they fall back.")]
        [Range(0f, 1f)] public float dropFade = 0.55f;
        [Tooltip("How far dropping rows sink in to the side, as a fraction of the climbers' swing.")]
        [Range(0f, 1f)] public float dropSwing = 0.4f;
        [Header("Win Pips")]
        [Tooltip("Standings rows show one pip per match after the callsign, filled in the pilot's colour for a win.")]
        public bool showWinPips = true;
        [Min(2f)] public float pipSize = 12f;
        [Min(0f)] public float pipGap = 6f;

        [Header("Callouts")]
        [Tooltip("Size of the MATCH POINT / UNCATCHABLE tag on the leader's row.")]
        [Min(8f)] public float tagTextSize = 20f;
        [Tooltip("Pixel-art icon after a bot's callsign, drawn in the muted text colour. Empty shows nothing.")]
        public Sprite botIcon;
        [Tooltip("Screen pixels per icon pixel; whole numbers keep the pixels crisp.")]
        [Min(1f)] public float botIconScale = 3f;
        [Tooltip("Show the rivalry line under the standings when two neighbouring pilots are within this many points.")]
        [Min(0)] public int rivalryWithin = 6;
        [Min(8f)] public float rivalryTextSize = 30f;

        [Header("Place Changes (cont.)")]
        [Tooltip("Quarter-beats between rows' place badges rolling over, top place first.")]
        [Min(0)] public int placeRollQuarters = 1;
        [Tooltip("Show a chevron with the places gained or lost beside each row that moved.")]
        public bool showPlaceChange = true;
        [Tooltip("Size of the place-change chevron and count, in reference pixels.")]
        [Min(8f)] public float changeSize = 30f;
        [Tooltip("Beats the standings hold before the screen closes.")]
        [Min(0f)] public float standingsHoldBeats = 8f;
    }
}
