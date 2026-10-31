using CQC.Game.UI.Palette;
using TMPro;
using UnityEngine;

namespace CQC.Game.PowerUps
{
    /// <summary>
    /// Every size, timing and colour of the power-up callout: the effect's name popping out of the ship that collected
    /// it, hopping to a slot above it, holding and leaving. The face colour comes from the effect.
    /// </summary>
    [CreateAssetMenu(fileName = "PowerUpCalloutJuice", menuName = "CQC/UI/Juice/Power-Up Callout", order = -880)]
    public sealed class PowerUpCalloutJuice : ScriptableObject
    {
        [Header("Look")]
        [Tooltip("Oxanium SemiBold.")]
        public TMP_FontAsset font;
        [Tooltip("Cap height of the text in world units.")]
        [Min(0.05f)] public float height = 0.55f;
        [Tooltip("Hard outline thickness (TMP SDF units, 0 to 1).")]
        [Range(0f, 1f)] public float outlineWidth = 0.25f;
        public Color outlineColor = Superficial35Palette.Black;
        [Tooltip("The text starts in this colour as it pops, then fades to the effect's colour.")]
        public Color flashColor = Superficial35Palette.White;
        [Min(0f)] public float flashTime = 0.12f;
        [Tooltip("Sorting order. Damage numbers use 520.")]
        public int sortingOrder = 515;

        [Header("Placement")]
        [Tooltip("Height of the first slot above the ship's centre, world units.")]
        public float anchorHeight = 2.3f;
        [Tooltip("Distance between stacked callouts, world units.")]
        [Min(0f)] public float stackSpacing = 0.7f;

        [Header("Motion")]
        [Tooltip("Pops in from nothing with this much OutBack overshoot (once) while hopping up from the ship.")]
        [Range(0f, 3f)] public float popOvershoot = 1.7f;
        [Min(0.01f)] public float popTime = 0.28f;
        [Min(0.01f)] public float hopTime = 0.28f;
        [Tooltip("Seconds between callouts that start together, e.g. two pickups in one frame.")]
        [Min(0f)] public float stagger = 0.04f;
        [Tooltip("Seconds the text holds after it lands.")]
        [Min(0f)] public float holdTime = 1.1f;
        [Tooltip("Collecting the same effect again while it shows settles it from this scale.")]
        [Range(1f, 1.15f)] public float refreshSettle = 1.15f;
        [Min(0.01f)] public float settleTime = 0.25f;
        [Tooltip("Fades and shrinks out over this long (InCubic).")]
        [Min(0.01f)] public float exitTime = 0.16f;
        [Range(0f, 1f)] public float exitScale = 0.85f;
    }
}
