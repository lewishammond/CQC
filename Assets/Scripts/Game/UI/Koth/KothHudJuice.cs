using CQC.Game.UI.Palette;
using TMPro;
using UnityEngine;

namespace CQC.Game.UI.Koth
{
    /// <summary>Every tunable of the King of the Hill HUD: status popup, hill pointer and presence chip. Edit the asset in Assets/Data/Koth.</summary>
    [CreateAssetMenu(menuName = "CQC/Koth/Koth Hud Juice", fileName = "KothHudJuice")]
    public sealed class KothHudJuice : ScriptableObject
    {
        [Header("Look (shared)")]
        public Sprite plateSprite;
        public TMP_FontAsset headingFont;
        public TMP_FontAsset bodyFont;
        [Tooltip("Accent colour of routine hill banners (the mode colour).")]
        public Superficial35Swatch modeColour = Superficial35Swatch.Violet;
        [Tooltip("Colour of the pointer while the hill is live and nobody holds it (neutral, like the hill).")]
        public Superficial35Swatch neutralColour = Superficial35Swatch.White;
        [Tooltip("Colour of the pointer while the next hill is still locked (greyed out, like the hill).")]
        public Superficial35Swatch pendingColour = Superficial35Swatch.Gray;
        [Tooltip("Warning colour while the hill is contested.")]
        public Superficial35Swatch contestedColour = Superficial35Swatch.Gold;
        [Tooltip("Width of the colour strip on a plate's left edge, in reference pixels.")]
        public float accentWidth = 8f;

        [Header("Status popup (top of the screen, match-wide)")]
        public float headlineSize = 40f;
        [Tooltip("Headline size for routine beats (next hill, hill live, contested, moving).")]
        public float statusHeadlineSize = 30f;
        [Tooltip("Padding round the text inside the plate, in reference pixels.")]
        public Vector2 padding = new(28f, 14f);
        [Tooltip("Distance from the top of the screen to the top of the plate, in reference pixels.")]
        public float topOffset = 150f;
        [Tooltip("Accent tier (hill taken): the plate settles from this scale.")]
        public float settleFrom = 1.35f;
        [Tooltip("Normal tier: the plate settles from this scale.")]
        public float statusSettleFrom = 1.12f;
        public float enterTime = 0.28f;
        [Tooltip("How far it slides up as it enters, in reference pixels.")]
        public float enterSlide = 18f;
        public float holdTime = 1.6f;
        public float statusHoldTime = 1.2f;
        public float exitTime = 0.16f;
        [Tooltip("Seconds before another CONTESTED popup may show (fights flicker in and out of the hill).")]
        public float contestedCooldown = 4f;
        [Tooltip("Seconds before another HILL TAKEN popup may show for the same holder retaking it.")]
        public float retakeCooldown = 3f;

        [Header("Hill pointer (per player: arrow to the hill while it is off-screen)")]
        [Tooltip("Arrow height in reference pixels.")]
        public float pointerSize = 30f;
        [Tooltip("Distance from the player's ship to the arrow, in reference pixels.")]
        public float pointerRingRadius = 150f;
        [Tooltip("Keeps the arrow this far inside the view edge, in reference pixels.")]
        public float pointerEdgeInset = 28f;
        [Tooltip("World units past the view edge the hill must be before the arrow shows.")]
        public float pointerOffscreenMargin = 2f;
        [Range(0f, 1f)] public float pointerAlpha = 0.95f;
        [Range(0f, 1f), Tooltip("Alpha while the hill is pending (still locked).")]
        public float pointerPendingAlpha = 0.6f;
        [Tooltip("Pulses per second while the hill is pending or contested.")]
        public float pointerPulseRate = 2f;
        public float pointerFadeTime = 0.2f;
        [Tooltip("Seconds of the new-hill ping: the arrow settles from Pointer Ping Scale when a hill is picked.")]
        public float pointerPingTime = 0.5f;
        public float pointerPingScale = 1.6f;

        [Header("Presence chip (per player: HOLDING / CONTESTED while inside the hill)")]
        public float chipTextSize = 26f;
        public Vector2 chipPadding = new(18f, 8f);
        [Tooltip("Distance from the bottom of the view to the bottom of the chip, in reference pixels.")]
        public float chipBottomOffset = 120f;
        public float chipSettleFrom = 1.12f;
        public float chipEnterTime = 0.2f;
        public float chipExitTime = 0.16f;
    }
}
