using UnityEngine;

namespace CQC.Game.AI.Ship.Modes
{
    /// <summary>
    /// Pure maths that keeps a hill holder's move points inside the ring: clamp a point to a share of the radius, and
    /// pull the point back toward the centre when the ship's momentum would carry it out. Allocation-free.
    /// </summary>
    public static class HillGeometry
    {
        /// <summary>
        /// <paramref name="point"/> if it lies within <paramref name="share"/> × <paramref name="radius"/> of
        /// <paramref name="centre"/>, else the point on that circle in its direction (the centre for a point on it).
        /// </summary>
        public static Vector2 ClampInside(Vector2 centre, float radius, Vector2 point, float share)
        {
            float limit = Mathf.Max(0f, radius * share);
            Vector2 offset = point - centre;
            float distance = offset.magnitude;
            if (distance <= limit)
                return point;
            return distance > 1e-4f ? centre + offset * (limit / distance) : centre;
        }

        /// <summary>
        /// True when a ship at <paramref name="position"/> moving at <paramref name="velocity"/> would be past
        /// <paramref name="share"/> × <paramref name="radius"/> from <paramref name="centre"/> in
        /// <paramref name="lookSeconds"/>, while moving outward.
        /// </summary>
        public static bool WillDriftOut(Vector2 centre, float radius, Vector2 position, Vector2 velocity, float lookSeconds,
            float share)
        {
            Vector2 outward = position - centre;
            if (Vector2.Dot(outward, velocity) <= 0f)
                return false;
            float limit = radius * share;
            return (position + velocity * Mathf.Max(0f, lookSeconds) - centre).sqrMagnitude > limit * limit;
        }

        /// <summary>
        /// The point to fly at so the ship stays in the ring: <paramref name="desired"/> clamped to
        /// <paramref name="share"/> of the radius, swapped for a point near the centre on the far side of the ship's
        /// drift when its momentum would carry it past that share.
        /// </summary>
        public static Vector2 KeepInside(Vector2 centre, float radius, Vector2 position, Vector2 velocity, float lookSeconds,
            float share, Vector2 desired)
        {
            Vector2 clamped = ClampInside(centre, radius, desired, share);
            if (!WillDriftOut(centre, radius, position, velocity, lookSeconds, share))
                return clamped;
            // Aim back across the centre against the drift so the brake points inward.
            Vector2 drift = velocity.sqrMagnitude > 1e-6f ? velocity.normalized : (position - centre).normalized;
            return centre - drift * (radius * share * 0.5f);
        }
    }
}
