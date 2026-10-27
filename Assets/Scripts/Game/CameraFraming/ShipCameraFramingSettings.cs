using UnityEngine;

namespace CQC.Game.CameraFraming
{
    /// <summary>
    /// How a player's camera breathes: it pulls back a little at speed, and pulls back and leans toward enemy ships
    /// that come close so the fight stays on screen. Read by <see cref="ShipCameraFraming"/> on the player camera prefab.
    /// </summary>
    [CreateAssetMenu(fileName = "ShipCameraFramingSettings", menuName = "CQC/Camera/Ship Camera Framing Settings")]
    public sealed class ShipCameraFramingSettings : ScriptableObject
    {
        [Header("Speed")]
        [Range(0f, 2f), Tooltip("Share of the ship's top speed where the camera starts pulling back.")]
        public float speedZoomStart = 0.3f;

        [Range(0.1f, 3f), Tooltip("Share of the ship's top speed where the speed pull-back is at its fullest. Above 1 so drifting past top speed still adds a little.")]
        public float speedZoomFull = 1.4f;

        [Range(0f, 1f), Tooltip("How much more the camera shows at full speed. 0.15 shows 15% more.")]
        public float speedZoomAmount = 0.15f;

        [Tooltip("How the pull-back builds between the start and full speeds (0 to 1 on both axes).")]
        public AnimationCurve speedZoomCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        [Header("Nearby ships")]
        [Min(0f), Tooltip("Enemy ships closer than this, in metres, are kept in view.")]
        public float nearbyRadius = 20f;

        [Min(0.01f), Tooltip("Ships fade in and out of the framing over this many metres at the edge of the radius, so the camera never pops.")]
        public float nearbyFadeDistance = 6f;

        [Min(0f), Tooltip("Space, in metres, kept between a framed ship and the edge of the screen.")]
        public float edgePadding = 4f;

        [Range(0f, 1f), Tooltip("How strongly the view leans toward nearby ships. 0 keeps your ship dead centre.")]
        public float leanStrength = 0.5f;

        [Range(0f, 0.5f), Tooltip("Furthest the view may lean, as a share of the screen height. Keeps your ship near the centre.")]
        public float maxLean = 0.12f;

        [Header("Recent attacker")]
        [Min(0f), Tooltip("Seconds the ship that last hit you stays a priority.")]
        public float attackerMemory = 3f;

        [Range(1f, 3f), Tooltip("The last attacker is framed from this much further away than other ships.")]
        public float attackerRadiusScale = 1.5f;

        [Range(1f, 5f), Tooltip("How much harder the view leans toward the last attacker than toward other ships.")]
        public float attackerLeanWeight = 2f;

        [Header("Limits and smoothing")]
        [Range(1f, 3f), Tooltip("Most the camera may ever pull back. 1.6 shows 60% more than normal.")]
        public float maxZoom = 1.6f;

        [Min(0f), Tooltip("Seconds to settle when pulling back. Shorter than zooming in so new threats appear quickly.")]
        public float zoomOutTime = 0.35f;

        [Min(0f), Tooltip("Seconds to settle when coming back in.")]
        public float zoomInTime = 0.9f;

        [Min(0f), Tooltip("Seconds to settle the lean toward nearby ships.")]
        public float leanTime = 0.6f;
    }
}
