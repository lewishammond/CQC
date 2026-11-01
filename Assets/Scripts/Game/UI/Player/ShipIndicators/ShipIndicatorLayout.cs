using UnityEngine;

namespace CQC.Game.UI.Player.ShipIndicators
{
    /// <summary>
    /// Where an off-screen ship arrow sits inside a player's view. Every point is in view-local units (canvas units) with
    /// the origin at the view centre, so the maths is the same whatever the view's size, aspect or the camera's dutch.
    /// </summary>
    public static class ShipIndicatorLayout
    {
        /// <summary>Whether <paramref name="point"/> lies inside the box of <paramref name="halfExtents"/> around the centre.</summary>
        public static bool IsInside(Vector2 point, Vector2 halfExtents) =>
            Mathf.Abs(point.x) <= halfExtents.x && Mathf.Abs(point.y) <= halfExtents.y;

        /// <summary>
        /// A point on the ring of <paramref name="radius"/> around <paramref name="ship"/> facing <paramref name="target"/>,
        /// kept inside <paramref name="edgeHalfExtents"/> so it never leaves the view, and its angle in degrees.
        /// </summary>
        public static Vector2 AroundShip(Vector2 ship, Vector2 target, float radius, Vector2 edgeHalfExtents, out float angle)
        {
            Vector2 offset = target - ship;
            Vector2 direction = offset.sqrMagnitude > 1e-8f ? offset.normalized : Vector2.up;
            angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;

            Vector2 point = ship + direction * radius;
            return new Vector2(
                Mathf.Clamp(point.x, -edgeHalfExtents.x, edgeHalfExtents.x),
                Mathf.Clamp(point.y, -edgeHalfExtents.y, edgeHalfExtents.y));
        }
    }
}
