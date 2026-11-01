using UnityEngine;

namespace CQC.Game.UI.Player.ShipIndicators
{
    /// <summary>Tunables for the off-screen ship arrows in each player's view. Edits apply live in Play Mode.</summary>
    [CreateAssetMenu(menuName = "CQC/UI/Ship Indicator Juice", fileName = "ShipIndicatorJuice")]
    public sealed class ShipIndicatorJuice : ScriptableObject
    {
        [Header("Size (1080p reference px)")]
        [Min(1f), Tooltip("Arrow height at full strength.")]
        public float arrowSize = 44f;

        [Min(0f), Tooltip("Gap kept between an arrow and the view border when the ship is near the edge of its view.")]
        public float edgeInset = 48f;

        [Min(0f), Tooltip("Radius of the ring of arrows around the player's ship.")]
        public float ringRadius = 150f;

        [Header("Strength by distance (world units)")]
        [Min(0f), Tooltip("At or nearer than this the arrow is at full strength.")]
        public float nearDistance = 15f;

        [Min(0f), Tooltip("At or further than this the arrow is at its faintest.")]
        public float farDistance = 80f;

        [Range(0f, 1f)] public float nearAlpha = 0.9f;
        [Range(0f, 1f)] public float farAlpha = 0.15f;
        [Range(0.05f, 1f), Tooltip("Evens out brightness across pilot colours: arrows brighter than this luminance " +
                                   "(e.g. yellow) are faded down to it, so no colour stands out. 1 = off.")]
        public float brightnessCap = 0.45f;

        [Range(0.1f, 1f), Tooltip("Arrow scale when far, relative to Arrow Size.")]
        public float farScale = 0.8f;

        [Header("Visibility")]
        [Min(0f), Tooltip("World units a ship must be past the view border before its arrow appears (about a ship radius).")]
        public float offscreenMargin = 1.5f;

        [Min(0.01f)] public float fadeInTime = 0.28f;
        [Min(0.01f)] public float fadeOutTime = 0.16f;

        private void OnValidate()
        {
            farDistance = Mathf.Max(farDistance, nearDistance + 0.01f);
        }
    }
}
