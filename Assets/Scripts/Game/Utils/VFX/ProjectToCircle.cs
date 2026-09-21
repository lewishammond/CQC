using UnityEngine;

namespace CQC.Game.Utils.VFX
{
    /*
     * Projects the arrow onto the edge of the circle in the direction
     * the source object is pointing, then rotates the arrow to face
     * back toward the source.
     *
     *                    ┌─ Arrow
     *                    ▼
     *               ↙   [<]
     *            .-----------.
     *          .'             '.
     *         /                 \
     *        |        △ ───►     |
     *        |      Source       |
     *         \                 /
     *          '.             .'
     *            '-----------'
     *
     *              Circle
     *
     *  1. Source facing direction ──────► Circle edge
     *  2. Place arrow at that point
     *  3. Arrow faces back toward Source ◄────
     */
    
    public partial class ProjectToCircle : MonoBehaviour
    {
        [Header("References")]
        public Transform circleCenter;
        public Transform directionObject;

        [Header("Circle")]
        public float radius = 5f;

        [Header("Arrow")]
        [Tooltip("Rotation correction if the direction object's sprite doesn't naturally point right.")]
        public float rotationOffset = 0f;

        private void Update()
        {
            if (circleCenter == null || directionObject == null)
                return;

            // Cache everything BEFORE moving the direction object.
            // This is important because directionObject may be a child of this transform.
            Vector2 sourcePosition = transform.position;
            Vector2 center = circleCenter.position;

            // The direction the directionObject is currently pointing in world space.
            Vector2 direction = directionObject.up;

            // Project the direction object onto the edge of the circle.
            Vector2 projectedPosition =
                center + direction.normalized * radius;

            // Work out the rotation needed to point back toward this object.
            Vector2 lookDirection =
                sourcePosition - projectedPosition;

            float angle =
                Mathf.Atan2(lookDirection.y, lookDirection.x)
                * Mathf.Rad2Deg;

            Quaternion projectedRotation =
                Quaternion.Euler(0f, 0f, angle + rotationOffset);

            // These are WORLD-SPACE assignments.
            // If directionObject is our child, Unity automatically calculates
            // the appropriate localPosition/localRotation for us.
            directionObject.SetPositionAndRotation(
                projectedPosition,
                projectedRotation
            );
        }
    }
}