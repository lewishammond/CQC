using CQC.Game.UI.Palette;
using TMPro;
using UnityEngine;

namespace CQC.Game.UI.Ctf
{
    /// <summary>Every tunable of the "flag captured" popup. Edit the asset in Assets/Data/CTF.</summary>
    [CreateAssetMenu(menuName = "CQC/CTF/Flag Captured Popup Juice", fileName = "FlagCapturedPopupJuice")]
    public sealed class FlagCapturedPopupJuice : ScriptableObject
    {
        [Header("Look")]
        public Sprite plateSprite;
        public TMP_FontAsset headingFont;
        public TMP_FontAsset bodyFont;
        public float headlineSize = 40f;
        public float lineSize = 26f;
        [Tooltip("Padding round the text inside the plate, in reference pixels.")]
        public Vector2 padding = new(28f, 14f);
        [Tooltip("Width of the scorer-colour strip on the plate's left edge, in reference pixels.")]
        public float accentWidth = 8f;
        [Tooltip("Gap between the headline and the second line, in reference pixels.")]
        public float lineGap = 2f;
        public Superficial35Swatch lineColour = Superficial35Swatch.Ice;

        [Header("Place (top of the player's view)")]
        [Tooltip("Distance from the top of the view to the top of the plate, in reference pixels.")]
        public float topOffset = 150f;

        [Header("Motion")]
        [Tooltip("Accent tier: the plate settles from this scale.")]
        public float settleFrom = 1.35f;
        public float enterTime = 0.28f;
        [Tooltip("How far it slides up as it enters, in reference pixels.")]
        public float enterSlide = 18f;
        [Tooltip("Seconds before the second line enters, after the headline.")]
        public float lineDelay = 0.25f;
        public float holdTime = 1.6f;
        public float exitTime = 0.16f;

        [Header("Taken / dropped / returned (normal tier)")]
        [Tooltip("Headline size for flag taken/dropped/returned, smaller than a capture.")]
        public float statusHeadlineSize = 30f;
        [Tooltip("Normal tier: the plate settles from this scale.")]
        public float statusSettleFrom = 1.12f;
        public float statusHoldTime = 1.2f;
    }
}
